using System;
using Unity.Collections;
using Unity.Entities;
using Unity.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;
using WorkflowKit.Core;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace WorkflowKit.Scene
{
    /// <summary>씬 ECS 데이터에 프로젝트의 관리형 정책과 모듈 범위를 연결합니다.</summary>
    internal sealed class SceneEntityScope : IDisposable
    {
        private readonly ModuleRegistry app;
        private readonly EntityManager manager;
        private readonly BaseSceneEntity definition;

        private sealed class DefaultSceneEntity : BaseSceneEntity
        {
            /// <summary>별도 규칙이 없는 Unity 씬의 기본 ECS 엔티티 정의입니다.</summary>
            /// <param name="path">Unity 씬의 경로 또는 이름입니다.</param>
            internal DefaultSceneEntity(string path) : base(path) { }
        }
        private ModuleRegistry scope;
        private bool configured;

        internal UnityScene Scene { get; }
        internal Entity SceneEntity { get; }
        internal ScenePreparationStatus Preparation => manager.GetComponentData<SceneEntityComponent>(SceneEntity).Status switch
        {
            SceneEntityStatus.Active => ScenePreparationStatus.Ready,
            SceneEntityStatus.Failed => ScenePreparationStatus.Failed,
            _ => ScenePreparationStatus.Waiting
        };

        /// <summary>새 씬 인스턴스를 식별할 ECS 엔티티를 만듭니다.</summary>
        /// <param name="app">공용 서비스와 월드를 소유한 앱 범위입니다.</param>
        /// <param name="scene">로드된 Unity 씬입니다.</param>
        /// <param name="definition">이 씬의 프로젝트 정책입니다. 생략할 수 있습니다.</param>
        /// <param name="lifetime">씬에 적용된 전환 또는 Override 정책입니다.</param>
        internal SceneEntityScope(ModuleRegistry app, UnityScene scene, BaseSceneEntity definition, SceneLifetime lifetime)
        {
            this.app = app;
            string scenePath = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
            this.definition = definition ?? new DefaultSceneEntity(scenePath);
            Scene = scene;
            manager = app.World.EntityManager;
            SceneEntity = this.definition.Create(app.Entities);

            FixedString512Bytes path = default;
            path.CopyFromTruncated(scenePath);
            manager.SetComponentData(SceneEntity, new SceneEntityComponent
            {
                Path = path, UnitySceneHandle = scene.handle, Lifetime = lifetime, Status = SceneEntityStatus.Preparing
            });
        }

        /// <summary>필수 씬 데이터를 준비하고 한 번만 모듈을 등록합니다.</summary>
        internal void Refresh()
        {
            if (Preparation != ScenePreparationStatus.Waiting || scope != null) return;
            try
            {
                if (!configured)
                {
                    configured = true;
                    var references = definition.GetRequiredSubScenes() ?? throw new InvalidOperationException("필수 SubScene 목록을 확인해 주세요.");
                    var dependencies = manager.GetBuffer<SceneSubSceneBufferElement>(SceneEntity);
                    foreach (var reference in references)
                        dependencies.Add(new SceneSubSceneBufferElement { Reference = reference });
                }

                if (!LoadDependencies() || !definition.IsSceneDataReady(app.World, SceneEntity) ||
                    SceneManager.GetActiveScene() != Scene) return;

                scope = app.CreateScope(definition.CreateSceneModules());
                if (SceneManager.GetActiveScene() != Scene)
                {
                    CloseScope(false);
                    return;
                }

                var data = manager.GetComponentData<SceneEntityComponent>(SceneEntity);
                data.ScopeOwner = scope.Entities.Owner;
                data.Status = SceneEntityStatus.Active;
                manager.SetComponentData(SceneEntity, data);
                definition.OnSceneReady(scope, SceneEntity);
            }
            catch (Exception error)
            {
                Release(false);
                ChangeStatus(SceneEntityStatus.Failed);
                Debug.LogException(error);
            }
        }

        /// <summary>활성 씬 변경 이벤트에서 기존 ECS 그룹을 즉시 일시 중지합니다.</summary>
        internal void StopRunning() => scope?.SetRunning(false);

        /// <summary>씬 ECS 데이터는 보존하고 일시 중지 상태를 기록합니다.</summary>
        internal void Suspend()
        {
            if (scope == null || Preparation != ScenePreparationStatus.Ready) return;
            ChangeStatus(SceneEntityStatus.Suspended);
            try { definition.OnSceneSuspended(scope, SceneEntity); }
            catch (Exception error) { Debug.LogException(error); }
        }

        /// <summary>보존한 범위를 복구하고 ECS 상태를 Active로 변경합니다.</summary>
        internal void Resume()
        {
            if (scope == null) return;
            scope.SetRunning(true);
            if (manager.GetComponentData<SceneEntityComponent>(SceneEntity).Status != SceneEntityStatus.Suspended) return;

            ChangeStatus(SceneEntityStatus.Active);
            try { definition.OnSceneResumed(scope, SceneEntity); }
            catch (Exception error) { Debug.LogException(error); }
        }

        /// <summary>이 씬이 소유할 Entity Scene 인스턴스를 로드합니다.</summary>
        /// <returns>필수 SubScene이 모두 로드되었으면 참입니다.</returns>
        private bool LoadDependencies()
        {
            int count = manager.GetBuffer<SceneSubSceneBufferElement>(SceneEntity, true).Length;
            if (count == 0) return true;

            var world = app.World.Unmanaged;
            if (app.World.GetExistingSystem<SceneSystem>() == SystemHandle.Null)
                throw new InvalidOperationException("필수 SubScene을 로드할 Unity SceneSystem이 필요합니다.");

            bool ready = true;
            for (int i = 0; i < count; i++)
            {
                var dependency = manager.GetBuffer<SceneSubSceneBufferElement>(SceneEntity, true)[i];
                if (dependency.SceneEntity == Entity.Null)
                {
                    dependency.SceneEntity = SceneSystem.LoadSceneAsync(world, dependency.Reference,
                        new SceneSystem.LoadParameters { Flags = SceneLoadFlags.NewInstance });
                    if (dependency.SceneEntity == Entity.Null)
                        throw new InvalidOperationException("필수 SubScene 에셋 참조를 확인해 주세요.");
                    var dependencies = manager.GetBuffer<SceneSubSceneBufferElement>(SceneEntity);
                    dependencies[i] = dependency;
                }
                if (SceneSystem.IsSceneLoaded(world, dependency.SceneEntity)) continue;

                var status = SceneSystem.GetSceneStreamingState(world, dependency.SceneEntity);
                if (status == SceneSystem.SceneStreamingState.FailedLoadingSceneHeader ||
                    status == SceneSystem.SceneStreamingState.LoadedWithSectionErrors)
                    throw new InvalidOperationException("필수 SubScene 데이터를 로드할 수 없습니다.");
                ready = false;
            }
            return ready;
        }

        /// <summary>씬 데이터의 실행 상태를 변경합니다.</summary>
        /// <param name="status">기록할 씬 상태입니다.</param>
        private void ChangeStatus(SceneEntityStatus status)
        {
            var data = manager.GetComponentData<SceneEntityComponent>(SceneEntity);
            data.Status = status;
            if (scope == null) data.ScopeOwner = Entity.Null;
            manager.SetComponentData(SceneEntity, data);
        }

        /// <summary>정책에 씬 종료를 알리고 일반 전환이면 모듈 범위를 해제합니다.</summary>
        /// <param name="worldShutdown">Unity가 월드 자체를 종료 중인지 나타냅니다.</param>
        private void CloseScope(bool worldShutdown)
        {
            var previous = scope;
            scope = null;
            if (previous == null) return;

            if (!worldShutdown) previous.SetRunning(false);
            try { definition.OnSceneExiting(previous, SceneEntity); }
            catch (Exception error) { Debug.LogException(error); }

            if (!worldShutdown) DisposeAfterSceneUpdate(previous);
        }

        /// <summary>다음 Unity 프레임의 메인 스레드에서 정지한 씬 시스템을 해제합니다.</summary>
        /// <param name="previous">실행을 중단한 씬의 모듈 범위입니다.</param>
        private static async void DisposeAfterSceneUpdate(ModuleRegistry previous)
        {
            try
            {
                await Awaitable.NextFrameAsync();
                if (previous.World.IsCreated) previous.Dispose();
            }
            catch (Exception error) { Debug.LogException(error); }
        }

        /// <summary>씬 모듈과 이 씬이 로드한 SubScene을 정리합니다.</summary>
        /// <param name="worldShutdown">Unity가 소유 데이터를 함께 해제하는 월드 종료인지 나타냅니다.</param>
        private void Release(bool worldShutdown)
        {
            CloseScope(worldShutdown);
            if (worldShutdown) return;

            using var dependencies = manager.GetBuffer<SceneSubSceneBufferElement>(SceneEntity, true).ToNativeArray(Allocator.Temp);
            var world = app.World.Unmanaged;
            foreach (var dependency in dependencies)
            {
                if (dependency.SceneEntity == Entity.Null || !manager.Exists(dependency.SceneEntity)) continue;
                try { SceneSystem.UnloadScene(world, dependency.SceneEntity, SceneSystem.UnloadParameters.DestroyMetaEntities); }
                catch (Exception error) { Debug.LogException(error); }
            }
            manager.GetBuffer<SceneSubSceneBufferElement>(SceneEntity).Clear();
        }

        /// <summary>Unity가 시스템을 종료할 때 관리형 씬 콜백을 닫습니다.</summary>
        internal void Shutdown() => Release(true);

        /// <summary>일반 씬 전환에서 ECS 모듈, SubScene과 씬 엔티티를 해제합니다.</summary>
        public void Dispose()
        {
            Release(false);
            manager.DestroyEntity(SceneEntity);
        }
    }
}
