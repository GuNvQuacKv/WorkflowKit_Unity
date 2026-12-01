using Unity.Entities;

namespace WorkflowKit.Scene
{
    /// <summary>앱 흐름의 전환 가능 여부와 최종 상태를 ECS에서 결정합니다.</summary>
    [DisableAutoCreation]
    internal partial struct GameFlowSystem : ISystem
    {
        /// <summary>앱 상태가 등록된 월드에서만 실행되도록 설정합니다.</summary>
        /// <param name="state">이 시스템이 속한 ECS 상태입니다.</param>
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<GameFlowStateComponent>();
        }

        /// <summary>씬 로드 결과를 반영하거나 다음 전환 요청을 검증합니다.</summary>
        /// <param name="state">앱 상태와 요청 버퍼가 있는 ECS 상태입니다.</param>
        public void OnUpdate(ref SystemState state)
        {
            var entity = SystemAPI.GetSingletonEntity<GameFlowStateComponent>();
            var manager = state.EntityManager;
            var flow = manager.GetComponentData<GameFlowStateComponent>(entity);
            if (flow.Status == GameFlowStatus.Loading)
            {
                var result = manager.GetComponentData<GameFlowLoadResultComponent>(entity);
                if (result.RequestId != flow.RequestId) return;

                flow.Failure = result.Failure;
                if (result.Failure == GameFlowFailure.None)
                {
                    flow.Current = flow.Target;
                    flow.Revision++;
                    flow.Status = GameFlowStatus.Active;
                }
                else
                {
                    flow.Status = GameFlowStatus.Failed;
                }
                manager.SetComponentData(entity, flow);
                return;
            }

            var requests = manager.GetBuffer<GameFlowTransitionBufferElement>(entity);
            if (requests.IsEmpty) return;
            var target = requests[0].Target;
            requests.RemoveAt(0);

            var edges = manager.GetBuffer<GameFlowEdgeBufferElement>(entity, true);
            foreach (GameFlowEdgeBufferElement edge in edges)
            {
                if (edge.From != flow.Current || edge.To != target) continue;
                flow.Target = target;
                flow.RequestId++;
                flow.Status = GameFlowStatus.Loading;
                flow.Failure = GameFlowFailure.None;
                manager.SetComponentData(entity, flow);
                return;
            }

            flow.Failure = GameFlowFailure.InvalidTransition;
            manager.SetComponentData(entity, flow);
        }
    }
}
