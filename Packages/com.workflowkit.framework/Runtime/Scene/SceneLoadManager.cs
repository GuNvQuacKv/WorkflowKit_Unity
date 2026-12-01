using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.SceneManagement;
using WorkflowKit.Core;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace WorkflowKit.Scene
{
    /// <summary>활성 씬에서 요구한 데이터와 모듈을 준비한 상태입니다.</summary>
    public enum ScenePreparationStatus : byte { Waiting, Ready, Failed }

    /// <summary>씬 기본 데이터에 따라 씬을 교체하거나 임시 Override를 여닫습니다.</summary>
    public sealed class SceneLoadManager
    {
        private enum Phase { Idle, Loading, PreparingOverride, Unloading }

        private readonly EntityManager manager;
        private readonly ISceneLoader loader;
        private readonly Entity stateEntity;
        private readonly IReadOnlyList<BaseSceneEntity> entities;
        private readonly HashSet<int> scenesBeforeLoad = new();
        private AsyncOperation operation;
        private SceneRequestBufferElement active;
        private Phase phase;
        private UnityScene previousScene;
        private SceneLoadStatus unloadResult;

        internal EcsQueue<SceneRequestBufferElement> Requests { private get; set; }
        public bool IsLoading => phase != Phase.Idle;
        public int OverrideDepth => manager.GetBuffer<SceneOverrideBufferElement>(stateEntity, true).Length;
        public ScenePreparationStatus ActivePreparation => manager.GetComponentData<SceneManagerComponent>(stateEntity).ActivePreparation;

        /// <summary>프로젝트의 로더와 ECS 응답 대상을 연결합니다.</summary>
        /// <param name="manager">씬 로드 결과를 기록할 월드의 매니저입니다.</param>
        /// <param name="loader">Unity 씬을 실제로 로드할 어댑터입니다.</param>
        /// <param name="stateEntity">씬 매니저 상태와 Override 목록이 저장된 엔티티입니다.</param>
        /// <param name="entities">에셋 경로에 따라 등록할 씬별 정책입니다.</param>
        internal SceneLoadManager(EntityManager manager, ISceneLoader loader, Entity stateEntity, IReadOnlyList<BaseSceneEntity> entities)
        {
            this.manager = manager;
            this.loader = loader;
            this.stateEntity = stateEntity;
            this.entities = entities;
        }

        /// <summary>현재 활성 씬의 ECS 데이터를 조회합니다.</summary>
        /// <param name="scene">조회한 씬 데이터를 반환합니다.</param>
        /// <returns>활성 Unity 씬의 ECS 연결을 확인할 수 있으면 참입니다.</returns>
        public bool TryGetActiveSceneData(out SceneEntityComponent scene)
        {
            var entity = manager.GetComponentData<SceneManagerComponent>(stateEntity).ActiveScene;
            if (entity != Entity.Null && manager.HasComponent<SceneEntityComponent>(entity))
            {
                scene = manager.GetComponentData<SceneEntityComponent>(entity);
                return true;
            }
            scene = default;
            return false;
        }

        /// <summary>활성 씬과 현재 준비 결과를 앱 ECS 데이터에 반영합니다.</summary>
        /// <param name="entity">활성 씬의 ECS 엔티티입니다.</param>
        /// <param name="preparation">ECS 데이터와 모듈의 준비 상태입니다.</param>
        internal void SetActiveSceneData(Entity entity, ScenePreparationStatus preparation)
        {
            var current = manager.GetComponentData<SceneManagerComponent>(stateEntity);
            if (current.ActiveScene == entity && current.ActivePreparation == preparation) return;
            manager.SetComponentData(stateEntity, new SceneManagerComponent { ActiveScene = entity, ActivePreparation = preparation });
        }

        /// <summary>씬 에셋 경로에 연결한 프로젝트 정책을 찾습니다.</summary>
        /// <param name="scene">정책을 조회할 Unity 씬입니다.</param>
        /// <returns>해당 씬에 등록한 정책입니다. 등록하지 않았으면 null입니다.</returns>
        internal BaseSceneEntity FindSceneEntity(UnityScene scene)
        {
            foreach (var entity in entities)
                if (SceneDefinition.Matches(scene, entity.Definition.Path)) return entity;
            return null;
        }

        /// <summary>씬 데이터에 지정한 방식으로 로드를 요청합니다.</summary>
        /// <param name="definition">Unity 씬 경로와 수명 정책입니다.</param>
        /// <param name="replyTo">로드 상태를 받을 엔티티입니다. 생략하면 결과를 기록하지 않습니다.</param>
        /// <param name="requestId">호출자가 결과를 구분할 요청 번호입니다.</param>
        /// <returns>요청 큐에 기록했으면 참입니다.</returns>
        public bool TryLoad(SceneDefinition definition, Entity replyTo = default, int requestId = 0)
        {
            string path = definition.NormalizePath();
            FixedString128Bytes scene = default;
            return path.Length != 0 && scene.CopyFrom(path) == CopyError.None &&
                Requests.TryEnqueue(new SceneRequestBufferElement
                {
                    Scene = scene,
                    Lifetime = definition.Lifetime,
                    ReplyTo = replyTo,
                    RequestId = requestId
                });
        }

        /// <summary>현재 Override를 닫고 바로 아래 씬으로 돌아가도록 요청합니다.</summary>
        /// <param name="replyTo">닫기 상태를 받을 엔티티입니다. 생략하면 결과를 기록하지 않습니다.</param>
        /// <param name="requestId">호출자가 결과를 구분할 요청 번호입니다.</param>
        /// <returns>요청 큐에 기록했으면 참입니다.</returns>
        public bool TryCloseOverride(Entity replyTo = default, int requestId = 0)
        {
            return Requests.TryEnqueue(new SceneRequestBufferElement
            {
                Operation = SceneRequestOperation.CloseOverride,
                ReplyTo = replyTo,
                RequestId = requestId
            });
        }

        /// <summary>Override 아래에서 Unity 씬과 ECS 범위를 보존할지 확인합니다.</summary>
        /// <param name="scene">이전 씬의 인스턴스입니다.</param>
        /// <returns>실행만 중지한 채 보존할 씬이면 참입니다.</returns>
        internal bool Retains(UnityScene scene)
        {
            foreach (var entry in manager.GetBuffer<SceneOverrideBufferElement>(stateEntity, true))
                if (entry.UnderlyingHandle == scene.handle && FindLoadedScene(entry.SceneHandle).isLoaded) return true;
            return false;
        }

        /// <summary>새 씬이 ECS의 Override 목록에 기록되어 있는지 확인합니다.</summary>
        /// <param name="scene">확인할 Unity 씬입니다.</param>
        /// <returns>씬 인스턴스에 적용할 수명 정책입니다.</returns>
        internal SceneLifetime GetLifetime(UnityScene scene)
        {
            foreach (var entry in manager.GetBuffer<SceneOverrideBufferElement>(stateEntity, true))
                if (entry.SceneHandle == scene.handle) return SceneLifetime.Override;
            return SceneLifetime.Transition;
        }

        /// <summary>현재 작업의 로드, 준비 또는 언로드 결과를 갱신합니다.</summary>
        internal void Update()
        {
            try
            {
                if (phase == Phase.PreparingOverride)
                {
                    var stack = manager.GetBuffer<SceneOverrideBufferElement>(stateEntity, true);
                    int current = stack[stack.Length - 1].SceneHandle;
                    if (SceneManager.GetActiveScene().handle != current || ActivePreparation == ScenePreparationStatus.Failed)
                        BeginCloseOverride(SceneLoadStatus.Failed);
                    else if (ActivePreparation == ScenePreparationStatus.Ready)
                        Finish(SceneLoadStatus.Complete);
                    return;
                }

                if (operation == null) return;
                if (!operation.isDone)
                {
                    Report(active, SceneLoadStatus.Loading, operation.progress);
                    return;
                }

                operation = null;
                if (phase == Phase.Unloading) Finish(unloadResult);
                else if (active.Lifetime == SceneLifetime.Override) ActivateOverride();
                else
                {
                    if (active.Mode == LoadSceneMode.Single) manager.GetBuffer<SceneOverrideBufferElement>(stateEntity).Clear();
                    Finish(SceneLoadStatus.Complete);
                }
            }
            catch (Exception error)
            {
                Finish(SceneLoadStatus.Failed);
                Debug.LogException(error);
            }
        }

        /// <summary>대기 중인 씬 요청을 수명 정책에 맞게 실행합니다.</summary>
        /// <param name="request">씬 로드 또는 Override 닫기 요청입니다.</param>
        internal void Load(SceneRequestBufferElement request)
        {
            if (IsLoading)
            {
                if (active.ReplyTo != request.ReplyTo) Report(request, SceneLoadStatus.Rejected);
                return;
            }

            active = request;
            try
            {
                if (request.Operation == SceneRequestOperation.CloseOverride)
                {
                    BeginCloseOverride(SceneLoadStatus.Complete);
                    return;
                }

                if (request.Lifetime == SceneLifetime.Transition) active.Mode = LoadSceneMode.Single;
                if (request.Lifetime == SceneLifetime.Override)
                {
                    previousScene = SceneManager.GetActiveScene();
                    if (!previousScene.IsValid() || !previousScene.isLoaded)
                    {
                        Finish(SceneLoadStatus.Rejected);
                        return;
                    }

                    scenesBeforeLoad.Clear();
                    for (int i = 0; i < SceneManager.sceneCount; i++) scenesBeforeLoad.Add(SceneManager.GetSceneAt(i).handle);
                    active.Mode = LoadSceneMode.Additive;
                }

                operation = loader.BeginLoad(in active);
                if (operation == null)
                {
                    Finish(SceneLoadStatus.Rejected);
                    return;
                }

                phase = Phase.Loading;
                Report(active, SceneLoadStatus.Loading);
            }
            catch (Exception error)
            {
                Finish(SceneLoadStatus.Failed);
                Debug.LogException(error);
            }
        }

        /// <summary>새로 로드된 Override를 활성 씬으로 지정하고 이전 씬을 보존합니다.</summary>
        private void ActivateOverride()
        {
            UnityScene loaded = default;
            var path = active.Scene.ToString();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var candidate = SceneManager.GetSceneAt(i);
                if (!scenesBeforeLoad.Contains(candidate.handle) && candidate.isLoaded && SceneDefinition.Matches(candidate, path))
                {
                    loaded = candidate;
                    break;
                }
            }

            if (!loaded.IsValid())
            {
                Finish(SceneLoadStatus.Failed);
                return;
            }
            if (SceneManager.GetActiveScene() != previousScene || !previousScene.isLoaded)
            {
                BeginUnload(loaded, SceneLoadStatus.Failed);
                return;
            }

            manager.GetBuffer<SceneOverrideBufferElement>(stateEntity).Add(new SceneOverrideBufferElement
            {
                SceneHandle = loaded.handle, UnderlyingHandle = previousScene.handle
            });
            if (SceneManager.SetActiveScene(loaded))
            {
                phase = Phase.PreparingOverride;
                Report(active, SceneLoadStatus.Loading, 0.99f);
                return;
            }

            var stack = manager.GetBuffer<SceneOverrideBufferElement>(stateEntity);
            stack.RemoveAt(stack.Length - 1);
            BeginUnload(loaded, SceneLoadStatus.Failed);
        }

        /// <summary>가장 최근 Override를 제거하고 보존한 아래 씬을 다시 활성화합니다.</summary>
        /// <param name="result">언로드가 끝나면 현재 요청에 기록할 결과입니다.</param>
        private void BeginCloseOverride(SceneLoadStatus result)
        {
            var stack = manager.GetBuffer<SceneOverrideBufferElement>(stateEntity);
            if (stack.IsEmpty)
            {
                Finish(SceneLoadStatus.Rejected);
                return;
            }

            var entry = stack[stack.Length - 1];
            var underlying = FindLoadedScene(entry.UnderlyingHandle);
            if (!underlying.isLoaded)
            {
                Finish(SceneLoadStatus.Failed);
                return;
            }

            var closing = FindLoadedScene(entry.SceneHandle);
            BeginUnload(closing, result);
            if (phase != Phase.Unloading && closing.isLoaded) return;
            stack = manager.GetBuffer<SceneOverrideBufferElement>(stateEntity);
            stack.RemoveAt(stack.Length - 1);
            SceneManager.SetActiveScene(underlying);
        }

        /// <summary>저장한 핸들을 Unity의 현재 로드 씬에 연결합니다.</summary>
        /// <param name="handle">Unity가 할당한 씬 인스턴스 핸들입니다.</param>
        /// <returns>로드된 씬 인스턴스이며 찾을 수 없으면 기본값입니다.</returns>
        private static UnityScene FindLoadedScene(int handle)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.handle == handle && scene.isLoaded) return scene;
            }
            return default;
        }

        /// <summary>씬 인스턴스를 언로드하고 결과를 기록할 때까지 기다립니다.</summary>
        /// <param name="scene">닫을 Unity 씬입니다.</param>
        /// <param name="result">언로드 완료 후 기록할 결과입니다.</param>
        private void BeginUnload(UnityScene scene, SceneLoadStatus result)
        {
            if (!scene.isLoaded)
            {
                Finish(result);
                return;
            }

            operation = SceneManager.UnloadSceneAsync(scene);
            if (operation == null)
            {
                Finish(SceneLoadStatus.Failed);
                return;
            }

            unloadResult = result;
            phase = Phase.Unloading;
            Report(active, SceneLoadStatus.Loading);
        }

        /// <summary>현재 요청의 최종 결과를 기록하고 다음 요청을 받을 상태로 돌아갑니다.</summary>
        /// <param name="status">완료, 거절 또는 실패 상태입니다.</param>
        private void Finish(SceneLoadStatus status)
        {
            phase = Phase.Idle;
            operation = null;
            scenesBeforeLoad.Clear();
            Report(active, status, status == SceneLoadStatus.Complete ? 1f : 0f);
        }

        /// <summary>씬을 요청한 엔티티에 현재 상태를 기록합니다.</summary>
        /// <param name="request">요청 번호와 결과를 받을 엔티티입니다.</param>
        /// <param name="status">기록할 상태입니다.</param>
        /// <param name="progress">0부터 1까지 표현한 진행률입니다.</param>
        private void Report(SceneRequestBufferElement request, SceneLoadStatus status, float progress = 0f)
        {
            EcsResults.TryWrite(manager, request.ReplyTo, new SceneLoadStateComponent
            {
                RequestId = request.RequestId,
                Status = status,
                Progress = progress
            });
        }
    }
}
