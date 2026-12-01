using System;
using Unity.Entities;
using WorkflowKit.Core;

namespace WorkflowKit.Scene
{
    /// <summary>ECS Simulation에서 앱의 Boot 진입과 활성 FSM 상태의 Update를 호출합니다.</summary>
    [WorldSystemFilter(WorldSystemFilterFlags.Default)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(LateSimulationSystemGroup))]
    internal partial class GameFlowUpdateSystem : SystemBase
    {
        private ModuleRegistry app;
        private SceneLoadManager scenes;
        private GameFlow flow;
        private string startupScene;
        private Action<ModuleRegistry> onInitialized;

        /// <summary>앱 서비스와 프로젝트의 시작 조건을 연결합니다.</summary>
        /// <param name="app">앱 수명의 공통 모듈이 등록된 범위입니다.</param>
        /// <param name="startupScene">Boot를 시작할 Unity 씬 경로입니다.</param>
        /// <param name="onInitialized">Boot 진입 뒤 실행할 프로젝트 콜백입니다.</param>
        internal void Configure(ModuleRegistry app, string startupScene, Action<ModuleRegistry> onInitialized)
        {
            this.app = app;
            this.startupScene = startupScene;
            this.onInitialized = onInitialized;
            scenes = app.Services.Get<SceneLoadManager>();
            app.Services.TryGet(out flow);
        }

        /// <summary>초기화와 활성 상태 갱신을 ECS 시간에 맞춰 실행합니다.</summary>
        protected override void OnUpdate()
        {
            if (onInitialized != null)
            {
                if (!string.IsNullOrEmpty(startupScene) &&
                    (!scenes.TryGetActiveSceneData(out var active) || active.Status != SceneEntityStatus.Active ||
                     !SceneDefinition.Matches(active.Path.ToString(), startupScene)))
                    return;

                var initialize = onInitialized;
                onInitialized = null;
                flow?.Initialize();
                initialize(app);
            }
            flow?.Update(SystemAPI.Time.DeltaTime);
        }
    }

    /// <summary>씬 범위 갱신 뒤 ECS LateSimulation에서 FSM의 LateUpdate를 호출합니다.</summary>
    [WorldSystemFilter(WorldSystemFilterFlags.Default)]
    [UpdateInGroup(typeof(LateSimulationSystemGroup))]
    [UpdateAfter(typeof(SceneEntitySystem))]
    internal partial class GameFlowLateUpdateSystem : SystemBase
    {
        internal GameFlow Flow { get; set; }

        /// <summary>활성 상태의 후반부 프레임 처리를 실행합니다.</summary>
        protected override void OnUpdate() => Flow?.LateUpdate(SystemAPI.Time.DeltaTime);
    }
}
