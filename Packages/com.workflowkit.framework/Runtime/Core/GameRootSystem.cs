using System;
using Unity.Entities;

namespace WorkflowKit.Core
{
    /// <summary>ECS 월드에서 앱 범위와 공용 서비스를 소유합니다.</summary>
    [DisableAutoCreation]
    public sealed partial class GameRootSystem : SystemBase
    {
        public ModuleRegistry Runtime { get; private set; }
        public event Action ShuttingDown;

        /// <summary>기본 게임 월드에 등록된 앱 시스템을 조회합니다.</summary>
        public static GameRootSystem Instance
        {
            get
            {
                var world = Unity.Entities.World.DefaultGameObjectInjectionWorld;
                return world != null && world.IsCreated ? world.GetExistingSystemManaged<GameRootSystem>() : null;
            }
        }

        /// <summary>설치할 공용 모듈을 현재 월드에 한 번 등록합니다.</summary>
        /// <param name="modules">씬 전환 중에도 유지할 앱 모듈입니다.</param>
        /// <returns>앱 수명의 서비스와 엔티티를 조회할 범위입니다.</returns>
        public ModuleRegistry Initialize(params IFrameworkModule[] modules)
        {
            if (Runtime != null) throw new InvalidOperationException("앱 범위는 월드에 한 번 초기화합니다.");
            if (modules == null) throw new ArgumentNullException(nameof(modules));
            var appModules = new IFrameworkModule[modules.Length + 1];
            appModules[0] = new GameTimeModule();
            Array.Copy(modules, 0, appModules, 1, modules.Length);
            return Runtime = new ModuleRegistry(World, appModules);
        }

        /// <summary>앱을 소유하는 이 시스템에는 별도의 프레임 작업이 없습니다.</summary>
        protected override void OnUpdate() { }

        /// <summary>Unity가 월드를 종료할 때 앱과 씬의 소유 서비스를 해제합니다.</summary>
        protected override void OnDestroy()
        {
            try { ShuttingDown?.Invoke(); }
            finally { Runtime?.DisposeForWorldShutdown(); }
        }
    }
}
