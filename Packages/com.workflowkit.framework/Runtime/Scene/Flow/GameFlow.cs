using System;
using System.Collections.Generic;
using Unity.Entities;
using WorkflowKit.Core;

namespace WorkflowKit.Scene
{
    /// <summary>ECS에 전환을 요청하고 확정된 앱 상태의 생명주기 콜백을 실행합니다.</summary>
    public sealed class GameFlow : IDisposable
    {
        private readonly IReadOnlyDictionary<GameState, GameStateBinding> bindings;
        private GameState enteredState;
        private int enteredRevision;
        private BaseGameState handler;
        private bool entered;
        private bool disposed;

        public Unity.Entities.World World { get; }
        public ServiceScope Services { get; }
        public Entity Entity { get; }
        public GameFlowStateComponent State => World.EntityManager.GetComponentData<GameFlowStateComponent>(Entity);

        /// <summary>앱에 등록된 ECS 상태와 프로젝트의 콜백을 연결합니다.</summary>
        /// <param name="context">앱 공통 서비스와 ECS 월드를 제공할 등록 문맥입니다.</param>
        /// <param name="entity">FSM 상태 컴포넌트와 전환 요청 버퍼를 가진 앱 엔티티입니다.</param>
        /// <param name="bindings">상태별 씬과 콜백을 지정한 설정입니다.</param>
        internal GameFlow(ModuleContext context, Entity entity, IReadOnlyDictionary<GameState, GameStateBinding> bindings)
        {
            World = context.World;
            Services = context.Services;
            Entity = entity;
            this.bindings = bindings;
        }

        /// <summary>ECS에 다음 상태로 전환할 요청을 제출합니다.</summary>
        /// <param name="target">진입하려는 앱 상태입니다.</param>
        /// <returns>요청을 기록했으면 참입니다. 전환 허용 여부는 ECS가 결정합니다.</returns>
        public bool TryRequest(GameState target)
        {
            if (disposed || !World.IsCreated || State.Status == GameFlowStatus.Loading) return false;
            var requests = World.EntityManager.GetBuffer<GameFlowTransitionBufferElement>(Entity);
            if (!requests.IsEmpty) return false;

            requests.Add(new GameFlowTransitionBufferElement { Target = target });
            return true;
        }

        /// <summary>앱 공통 서비스 초기화가 끝나면 Boot 상태의 Enter를 실행합니다.</summary>
        internal void Initialize() => SyncState(State);

        /// <summary>전환 확정을 동기화하고 활성 상태의 Update를 실행합니다.</summary>
        /// <param name="deltaTime">현재 프레임의 경과 초입니다.</param>
        internal void Update(float deltaTime)
        {
            if (disposed || !World.IsCreated) return;
            var state = State;
            if (state.Status != GameFlowStatus.Active) return;

            SyncState(state);
            handler?.Update(enteredState, this, deltaTime);
        }

        /// <summary>현재 프레임에 진입이 끝난 활성 상태의 LateUpdate를 실행합니다.</summary>
        /// <param name="deltaTime">현재 프레임의 경과 초입니다.</param>
        internal void LateUpdate(float deltaTime)
        {
            if (disposed || !entered || !World.IsCreated) return;
            var state = State;
            if (state.Status == GameFlowStatus.Active && state.Revision == enteredRevision)
                handler?.LateUpdate(enteredState, this, deltaTime);
        }

        /// <summary>성공한 전환에 대해 이전 상태의 Exit와 새 상태의 Enter를 호출합니다.</summary>
        /// <param name="state">ECS가 확정한 현재 상태와 전환 번호입니다.</param>
        private void SyncState(GameFlowStateComponent state)
        {
            if (entered && enteredRevision == state.Revision) return;
            ExitCurrent();

            enteredState = state.Current;
            enteredRevision = state.Revision;
            handler = bindings.TryGetValue(state.Current, out var binding) ? binding.Handler : null;
            entered = true;
            handler?.Enter(enteredState, this);
        }

        /// <summary>진입했던 상태의 종료 콜백을 한 번 호출합니다.</summary>
        private void ExitCurrent()
        {
            if (!entered) return;
            entered = false;
            handler?.Exit(enteredState, this);
        }

        /// <summary>앱 종료 시 마지막으로 진입한 상태를 닫습니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ExitCurrent();
        }
    }
}
