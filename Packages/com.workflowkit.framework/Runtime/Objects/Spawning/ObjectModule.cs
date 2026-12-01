using Unity.Entities;
using WorkflowKit.Core;

namespace WorkflowKit.Objects
{
    public sealed class ObjectModule : IFrameworkModule
    {
        /// <summary>스폰과 회수 요청을 고정 틱 후반에 처리합니다.</summary>
        /// <param name="context">이 모듈을 실행할 월드 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            var manager = context.World.EntityManager;
            var entities = context.Entities;
            context.AddQueue<SpawnRequestBufferElement>(FrameworkPhase.Resolve, request => Spawn(manager, entities, request));
            context.AddQueue<DespawnRequestBufferElement>(FrameworkPhase.Resolve, request =>
            {
                if (manager.Exists(request.Instance) && !manager.HasComponent<Prefab>(request.Instance))
                    manager.DestroyEntity(request.Instance);
            });
        }

        /// <summary>지정된 범위에서 프리팹을 인스턴스화하고 요청자에게 결과를 기록합니다.</summary>
        /// <param name="manager">스폰 결과를 기록할 월드 매니저입니다.</param>
        /// <param name="entities">기본 소유 범위를 제공하는 엔티티 등록기입니다.</param>
        /// <param name="request">프리팹, 수신자와 소유 범위를 담은 요청입니다.</param>
        private static void Spawn(EntityManager manager, EntityScope entities, SpawnRequestBufferElement request)
        {
            bool spawned = entities.TryInstantiate(request.Prefab, out var instance, request.ScopeOwner);
            EcsResults.TryWrite(manager, request.ReplyTo, new SpawnResultComponent { Succeeded = spawned, Instance = instance });
        }
    }
}
