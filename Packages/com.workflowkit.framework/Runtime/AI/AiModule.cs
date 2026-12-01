using System;
using WorkflowKit.Core;

namespace WorkflowKit.AI
{
    public sealed class AiModule : IFrameworkModule
    {
        private readonly IAiDecisionPolicy policy;

        /// <summary>프로젝트에서 사용할 AI 결정 규칙을 연결합니다.</summary>
        /// <param name="policy">행동 의도를 계산할 정책입니다.</param>
        public AiModule(IAiDecisionPolicy policy)
        {
            this.policy = policy ?? throw new ArgumentNullException(nameof(policy));
        }

        /// <summary>계획 단계에서 AI 요청을 받아 의도를 기록합니다.</summary>
        /// <param name="context">AI 판단을 실행할 월드 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            var manager = context.World.EntityManager;
            context.AddQueue<AiRequestBufferElement>(FrameworkPhase.Plan, request =>
            {
                if (manager.Exists(request.Actor))
                    EcsResults.TryWrite(manager, request.Actor, policy.Decide(in request));
            });
        }
    }
}
