using System;
using Unity.Entities;
using WorkflowKit.Core;

namespace WorkflowKit.Scene
{
    /// <summary>기본 ECS 월드에 앱 수명 모듈과 씬 실행 시스템을 연결하는 기반입니다.</summary>
    public abstract partial class BaseSceneSystem : SystemBase
    {
        /// <summary>앱 FSM을 시작할 씬 경로입니다. 생략하면 첫 ECS 프레임에 시작합니다.</summary>
        protected virtual string StartupScene => null;

        /// <summary>씬 매니저 다음에 초기화할 앱 모듈을 만듭니다.</summary>
        /// <returns>월드와 함께 유지할 공통 모듈입니다.</returns>
        protected virtual IFrameworkModule[] CreateAppModules() => Array.Empty<IFrameworkModule>();

        /// <summary>씬 엔티티 정의와 Unity 로더를 연결할 씬 모듈입니다.</summary>
        /// <returns>앱에서 사용할 씬 모듈입니다.</returns>
        protected virtual SceneModule CreateSceneModule() => new SceneModule();

        /// <summary>공통 서비스와 Boot 상태가 준비되면 Logo로 전환합니다.</summary>
        /// <param name="app">초기화된 앱 범위입니다.</param>
        protected virtual void OnInitialized(ModuleRegistry app)
        {
            if (app.Services.TryGet<GameFlow>(out var flow)) flow.TryRequest(GameState.Logo);
        }

        /// <summary>첫 ECS 프레임에 씬 매니저와 공통 시스템을 등록합니다.</summary>
        protected sealed override void OnUpdate()
        {
            Enabled = false;
            var appModules = CreateAppModules() ??
                throw new InvalidOperationException("앱 공용 모듈 목록을 확인해 주세요.");
            var modules = new IFrameworkModule[appModules.Length + 1];
            modules[0] = CreateSceneModule();
            Array.Copy(appModules, 0, modules, 1, appModules.Length);

            var root = World.GetOrCreateSystemManaged<GameRootSystem>();
            var app = root.Initialize(modules);
            var scenes = World.GetExistingSystemManaged<SceneEntitySystem>();
            scenes.Configure(app);
            root.ShuttingDown += scenes.Shutdown;

            World.GetExistingSystemManaged<GameFlowUpdateSystem>().Configure(app, StartupScene, OnInitialized);
            if (app.Services.TryGet<GameFlow>(out var flow))
                World.GetExistingSystemManaged<GameFlowLateUpdateSystem>().Flow = flow;
        }
    }
}
