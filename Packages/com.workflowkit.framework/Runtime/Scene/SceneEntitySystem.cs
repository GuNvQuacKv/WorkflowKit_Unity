using Unity.Entities;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using WorkflowKit.Core;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace WorkflowKit.Scene
{
    /// <summary>씬 매니저의 수명 정책에 따라 활성·보존 씬의 ECS 범위를 관리합니다.</summary>
    [WorldSystemFilter(WorldSystemFilterFlags.Default)]
    [UpdateInGroup(typeof(LateSimulationSystemGroup))]
    internal sealed partial class SceneEntitySystem : SystemBase
    {
        private ModuleRegistry app;
        private SceneLoadManager loads;
        private readonly List<SceneEntityScope> retained = new();
        private SceneEntityScope active;
        private bool changed = true;

        /// <summary>앱 수명 동안 활성 씬 전환을 감시합니다.</summary>
        /// <param name="app">씬과 같은 월드에 있는 앱 공통 등록기입니다.</param>
        internal void Configure(ModuleRegistry app)
        {
            this.app = app;
            loads = app.Services.Get<SceneLoadManager>();
            loads.SetActiveSceneData(Entity.Null, ScenePreparationStatus.Waiting);
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
        }

        /// <summary>현재 씬의 ECS 범위를 준비하고 수명이 끝난 범위를 해제합니다.</summary>
        protected override void OnUpdate()
        {
            if (app == null || !app.World.IsCreated) return;
            for (int i = retained.Count - 1; i >= 0; i--)
            {
                var scope = retained[i];
                if (scope.Scene.isLoaded && (scope.Scene == SceneManager.GetActiveScene() || loads.Retains(scope.Scene))) continue;
                retained.RemoveAt(i);
                scope.Dispose();
            }

            if (changed)
            {
                var scene = SceneManager.GetActiveScene();
                if (!scene.IsValid() || !scene.isLoaded) return;

                changed = false;
                if (active?.Scene != scene)
                {
                    var previous = active;
                    active = null;
                    if (previous != null)
                    {
                        if (previous.Scene.isLoaded && loads.Retains(previous.Scene))
                        {
                            retained.Add(previous);
                            previous.Suspend();
                        }
                        else previous.Dispose();
                    }
                    if (changed) return;

                    int index = retained.FindIndex(scope => scope.Scene == scene);
                    if (index < 0) active = new SceneEntityScope(app, scene, loads.FindSceneEntity(scene), loads.GetLifetime(scene));
                    else
                    {
                        active = retained[index];
                        retained.RemoveAt(index);
                    }
                }

                active.Resume();
                if (changed) return;
            }

            active?.Refresh();
            if (!changed && active != null) loads.SetActiveSceneData(active.SceneEntity, active.Preparation);
        }

        /// <summary>활성 씬 전환 즉시 이전 그룹을 중지하고 실제 등록 변경을 예약합니다.</summary>
        /// <param name="previous">이전 활성 씬입니다.</param>
        /// <param name="next">새 활성 씬입니다.</param>
        private void OnActiveSceneChanged(UnityScene previous, UnityScene next)
        {
            changed = true;
            loads.SetActiveSceneData(Entity.Null, ScenePreparationStatus.Waiting);
            active?.StopRunning();
        }

        /// <summary>씬 감시와 앱이 보유한 모든 씬 범위를 해제합니다.</summary>
        protected override void OnDestroy() => Shutdown();

        /// <summary>앱 서비스 해제 전에 씬 종료 콜백과 Unity 이벤트 구독을 닫습니다.</summary>
        internal void Shutdown()
        {
            if (app == null) return;
            app = null;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            active?.Shutdown();
            active = null;
            foreach (var scope in retained) scope.Shutdown();
            retained.Clear();
        }
    }
}
