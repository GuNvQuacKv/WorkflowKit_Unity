using System.Collections.Generic;

namespace WorkflowKit.Scene
{
    /// <summary>ECS가 승인한 전환을 씬 매니저에 요청하고 준비 결과를 돌려줍니다.</summary>
    internal sealed class GameFlowSceneBridge
    {
        private readonly GameFlow flow;
        private readonly SceneLoadManager sceneManager;
        private readonly IReadOnlyDictionary<GameState, GameStateBinding> bindings;
        private int submittedRequestId;
        private string expectedScene;

        /// <summary>FSM과 실제 Unity 씬 로딩을 연결합니다.</summary>
        /// <param name="flow">전환 상태와 응답 엔티티를 제공할 FSM입니다.</param>
        /// <param name="sceneManager">활성 씬 준비 여부를 제공할 매니저입니다.</param>
        /// <param name="bindings">앱 상태마다 연결된 Unity 씬 정보입니다.</param>
        internal GameFlowSceneBridge(GameFlow flow, SceneLoadManager sceneManager,
            IReadOnlyDictionary<GameState, GameStateBinding> bindings)
        {
            this.flow = flow;
            this.sceneManager = sceneManager;
            this.bindings = bindings;
        }

        /// <summary>전환 요청을 한 번 전달하고 씬 로드 및 정책 완료 여부를 보고합니다.</summary>
        internal void Update()
        {
            var state = flow.State;
            if (state.Status != GameFlowStatus.Loading) return;

            if (submittedRequestId != state.RequestId)
            {
                submittedRequestId = state.RequestId;
                Submit(state);
                return;
            }

            var load = flow.World.EntityManager.GetComponentData<SceneLoadStateComponent>(flow.Entity);
            if (load.RequestId != state.RequestId || load.Status == SceneLoadStatus.Loading) return;
            if (load.Status == SceneLoadStatus.Rejected)
            {
                Report(state.RequestId, GameFlowFailure.SceneRequestRejected);
                return;
            }
            if (load.Status == SceneLoadStatus.Failed)
            {
                Report(state.RequestId, GameFlowFailure.SceneLoadFailed);
                return;
            }

            if (!sceneManager.TryGetActiveSceneData(out var active)) return;
            if (!SceneDefinition.Matches(active.Path.ToString(), expectedScene))
            {
                Report(state.RequestId, GameFlowFailure.SceneNotActive);
                return;
            }

            if (active.Status == SceneEntityStatus.Active)
                Report(state.RequestId, GameFlowFailure.None);
            else if (active.Status == SceneEntityStatus.Failed)
                Report(state.RequestId, GameFlowFailure.ScenePreparationFailed);
        }

        /// <summary>승인된 상태의 프로젝트 씬을 로드 큐에 기록합니다.</summary>
        /// <param name="state">대상 상태와 요청 번호를 담은 FSM 상태입니다.</param>
        private void Submit(GameFlowStateComponent state)
        {
            if (!bindings.TryGetValue(state.Target, out var binding) || string.IsNullOrWhiteSpace(binding.Scene))
            {
                Report(state.RequestId, GameFlowFailure.MissingScene);
                return;
            }

            expectedScene = binding.Definition.NormalizePath();
            if (!sceneManager.TryLoad(binding.Definition, flow.Entity, state.RequestId))
                Report(state.RequestId, GameFlowFailure.SceneRequestRejected);
        }

        /// <summary>씬 준비 결과를 ECS FSM에 전달합니다.</summary>
        /// <param name="requestId">완료한 FSM 전환의 요청 번호입니다.</param>
        /// <param name="failure">실패 사유입니다. 정상 완료는 None입니다.</param>
        private void Report(int requestId, GameFlowFailure failure)
        {
            flow.World.EntityManager.SetComponentData(flow.Entity, new GameFlowLoadResultComponent
            {
                RequestId = requestId,
                Failure = failure
            });
        }
    }
}
