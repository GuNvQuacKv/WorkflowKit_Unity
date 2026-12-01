using System;
using WorkflowKit.Core;

namespace WorkflowKit.Physics
{
    public sealed class PhysicsModule : IFrameworkModule
    {
        private readonly IPhysicsBackend backend;

        /// <summary>해당 프로젝트의 충돌 월드를 연결합니다.</summary>
        /// <param name="backend">충돌 질의를 처리할 구현입니다.</param>
        public PhysicsModule(IPhysicsBackend backend)
        {
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
        }

        /// <summary>충돌 큐와 결과 기록을 고정 틱의 계획 단계에 등록합니다.</summary>
        /// <param name="context">물리 모듈을 실행할 월드 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            var manager = context.World.EntityManager;
            context.AddQueue<CollisionRequestBufferElement>(FrameworkPhase.Plan, request =>
            {
                if (!manager.Exists(request.ReplyTo)) return;
                var hit = backend.Cast(in request);
                if (!manager.Exists(request.ReplyTo)) return;
                if (manager.HasComponent<CollisionResultComponent>(request.ReplyTo)) manager.SetComponentData(request.ReplyTo, hit);
                else manager.AddComponentData(request.ReplyTo, hit);
            });
        }
    }
}
