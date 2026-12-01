using WorkflowKit.Core;

namespace WorkflowKit.Movement
{
    public sealed class MovementModule : IFrameworkModule
    {
        /// <summary>고정 틱 이동 시스템을 등록합니다.</summary>
        /// <param name="context">시스템을 생성할 월드 문맥입니다.</param>
        public void Register(ModuleContext context) => context.AddSystem<MovementSystem>(FrameworkPhase.Move);
    }
}
