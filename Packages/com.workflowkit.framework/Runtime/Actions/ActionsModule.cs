using System;
using WorkflowKit.Core;

namespace WorkflowKit.Actions
{
    public sealed class ActionsModule : IFrameworkModule
    {
        private readonly IActionHandler handler;

        /// <summary>게임의 행동 처리기를 연결합니다.</summary>
        /// <param name="handler">행동 지원 여부와 실행 결과를 처리하는 구현입니다.</param>
        public ActionsModule(IActionHandler handler)
        {
            this.handler = handler ?? throw new ArgumentNullException(nameof(handler));
        }

        /// <summary>행동 요청을 받아 엔티티의 실행 상태에 반영합니다.</summary>
        /// <param name="context">행동을 처리할 월드 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            var manager = context.World.EntityManager;
            context.AddQueue<ActionRequestBufferElement>(FrameworkPhase.Resolve, request =>
            {
                if (!manager.Exists(request.Actor)) return;
                var current = manager.HasComponent<ActionStateComponent>(request.Actor)
                    ? manager.GetComponentData<ActionStateComponent>(request.Actor) : default;
                if (request.Operation != ActionOperation.Begin && current.ActiveAction != request.Action) return;
                if (request.Sequence <= current.LastSequence || request.Action.IsEmpty) return;
                if (!handler.TryApply(in request, in current)) return;
                EcsResults.TryWrite(manager, request.Actor, new ActionStateComponent
                {
                    ActiveAction = request.Operation == ActionOperation.Begin ? request.Action : default,
                    LastSequence = request.Sequence
                });
            });
        }
    }
}
