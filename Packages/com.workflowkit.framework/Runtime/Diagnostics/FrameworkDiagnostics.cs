using WorkflowKit.Core;

namespace WorkflowKit.Diagnostics
{
    public struct DiagnosticsSnapshot
    {
        public bool WorldAlive;
        public int EntityCount;
        public int RegisteredModules;
        public int ScheduledSystems;
    }

    public sealed class FrameworkDiagnostics
    {
        private readonly ModuleContext context;

        /// <summary>조회할 월드의 등록 문맥을 보관합니다.</summary>
        /// <param name="context">진단할 월드 문맥입니다.</param>
        internal FrameworkDiagnostics(ModuleContext context)
        {
            this.context = context;
        }

        /// <summary>현재 월드와 등록된 모듈의 상태를 조회합니다.</summary>
        /// <returns>월드와 등록 상태를 담은 스냅샷입니다.</returns>
        public DiagnosticsSnapshot Read()
        {
            bool alive = context.World.IsCreated;
            return new DiagnosticsSnapshot
            {
                WorldAlive = alive,
                EntityCount = alive ? context.World.EntityManager.UniversalQuery.CalculateEntityCount() : 0,
                RegisteredModules = context.RegisteredModules,
                ScheduledSystems = context.ScheduledSystems
            };
        }
    }

    public sealed class DiagnosticsModule : IFrameworkModule
    {
        /// <summary>현재 월드에 대한 요청 기반 진단 서비스를 등록합니다.</summary>
        /// <param name="context">진단 서비스의 등록 문맥입니다.</param>
        public void Register(ModuleContext context) => context.Services.Register(new FrameworkDiagnostics(context));
    }
}
