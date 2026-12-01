using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using WorkflowKit.Core;

namespace WorkflowKit.Input
{
    /// <summary>ECS 입력 상태와 액션 이벤트를 관리하고 활성 레이어의 리스너에 전달합니다.</summary>
    /// <remarks>메인 스레드에서 범위와 리스너를 관리합니다. 입력 소스는 TryEnqueue로 값을 복사합니다.</remarks>
    public sealed class InputManager : IDisposable
    {
        private sealed class Listener
        {
            public InputListenerScope Scope;
            public FixedString64Bytes Id;
            public FixedString64Bytes Action;
            public FixedString64Bytes State;
            public InputEventPhase Phases;
            public Entity Target;
            public Action<InputActionEventBufferElement> Receive;
        }

        private readonly Unity.Entities.World world;
        private readonly EcsQueue<InputActionEventBufferElement> incoming;
        private readonly EntityQuery masks;
        private readonly List<InputListenerScope> overrides = new();
        private readonly Dictionary<FixedString64Bytes, Listener> listeners = new();
        private readonly Dictionary<(long Layer, FixedString64Bytes Action), List<Listener>> routes = new();
        private readonly List<Listener> recipients = new();
        private long nextLayer;
        private bool disposed;

        /// <summary>월드의 InputContextComponent를 조회할 엔티티입니다.</summary>
        public Entity ContextEntity { get; }

        /// <summary>현재 ECS 입력 상태의 스냅샷입니다.</summary>
        public InputContextComponent Context => GetManager().GetComponentData<InputContextComponent>(ContextEntity);

        /// <summary>활성화된 공통 입력 마스크가 있거나 입력 관리자가 종료됐는지 확인합니다.</summary>
        public bool IsMasked => disposed || !world.IsCreated || !masks.IsEmpty;

        private long ActiveLayer => overrides.Count == 0 ? 0 : overrides[^1].LayerId;

        /// <summary>월드에 입력 상태를 만들고 기존 마스크와 액션 큐를 연결합니다.</summary>
        /// <param name="context">입력 엔티티와 서비스가 속할 범위입니다.</param>
        /// <param name="incoming">Receive에서 비울 ECS 입력 큐입니다.</param>
        /// <param name="initialState">처음에 활성화할 프로젝트 상태입니다.</param>
        internal InputManager(ModuleContext context, EcsQueue<InputActionEventBufferElement> incoming,
            FixedString64Bytes initialState)
        {
            world = context.World;
            this.incoming = incoming;
            ContextEntity = context.Entities.Create(typeof(InputContextComponent));
            var manager = world.EntityManager;
            manager.SetComponentData(ContextEntity, new InputContextComponent
            {
                BaseState = initialState, ActiveState = initialState, Revision = 1
            });
            masks = manager.CreateEntityQuery(ComponentType.ReadOnly<InputMaskComponent>());
        }

        /// <summary>기본 레이어에 화면 또는 기능별 리스너 범위를 만듭니다.</summary>
        /// <returns>정리 시 Dispose를 호출할 독립 리스너 범위입니다.</returns>
        public InputListenerScope CreateScope()
        {
            GetManager();
            return new InputListenerScope(this);
        }

        /// <summary>기본 입력 상태를 바꿉니다. 임시 레이어가 열려 있으면 닫은 뒤 적용합니다.</summary>
        /// <param name="state">프로젝트가 정한 입력 상태 키입니다.</param>
        public void SetState(FixedString64Bytes state)
        {
            if (state.IsEmpty) throw new ArgumentException("입력 상태를 지정해 주세요.", nameof(state));
            var input = Context;
            if (input.BaseState.Equals(state)) return;
            input.BaseState = state;
            Publish(input, ActiveLayer);
        }

        /// <summary>새 상태와 전용 리스너 레이어를 올립니다. 해제하면 아래 레이어로 돌아갑니다.</summary>
        /// <param name="state">임시 레이어에서 활성화할 프로젝트 상태 키입니다.</param>
        /// <returns>이 레이어 전용 리스너를 등록하고 해제할 범위입니다.</returns>
        public InputListenerScope PushOverride(FixedString64Bytes state)
        {
            if (state.IsEmpty) throw new ArgumentException("Override 입력 상태를 지정해 주세요.", nameof(state));
            var input = Context;
            long previous = ActiveLayer;
            var scope = new InputListenerScope(this, checked(++nextLayer), state);
            overrides.Add(scope);
            Publish(input, previous);
            return scope;
        }

        /// <summary>장치 입력을 현재 상태의 이벤트로 기록합니다. 공통 입력 마스크 동안의 입력은 폐기합니다.</summary>
        /// <param name="input">값을 복사할 액션 또는 키 이벤트입니다.</param>
        /// <returns>유효한 이벤트가 ECS 큐에 저장됐으면 참입니다.</returns>
        public bool TryEnqueue(InputActionEventBufferElement input)
        {
            if (input.Action.IsEmpty || IsMasked ||
                input.Phase is not (InputEventPhase.Started or InputEventPhase.Performed or InputEventPhase.Canceled))
                return false;

            input.ContextRevision = Context.Revision;
            return incoming.TryEnqueue(input);
        }

        /// <summary>고유 키가 가리키는 리스너 하나를 제거합니다.</summary>
        /// <param name="listenerId">이 월드에 등록한 리스너 키입니다.</param>
        /// <returns>등록을 찾아 제거했으면 참입니다.</returns>
        public bool Unregister(FixedString64Bytes listenerId)
        {
            if (!listeners.Remove(listenerId, out var listener)) return false;
            listener.Scope.ListenerIds.Remove(listenerId);
            RemoveRoute(listener);
            return true;
        }

        /// <summary>월드의 모든 리스너와 Override를 제거하고 기본 상태로 돌아갑니다.</summary>
        /// <remarks>기본 레이어의 범위는 이후 다시 사용할 수 있습니다. 대기 중인 기존 이벤트는 폐기합니다.</remarks>
        public void ClearAll()
        {
            if (disposed || !world.IsCreated) return;
            ResetListeners();
            Publish(Context, previousLayer: 0, invalidate: true);
        }

        /// <summary>소유 리스너를 해제하고 입력 마스크 조회를 닫습니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ResetListeners();
            if (world.IsCreated) masks.Dispose();
        }

        /// <summary>액션과 레이어에 고유 리스너를 연결합니다.</summary>
        /// <param name="scope">등록을 소유할 리스너 범위입니다.</param>
        /// <param name="listenerId">월드 안에서 유일한 등록 키입니다.</param>
        /// <param name="action">라우팅할 키 또는 액션입니다.</param>
        /// <param name="callback">활성 상태에서 이벤트를 받을 함수입니다.</param>
        /// <param name="state">허용할 상태입니다. 비어 있으면 상태를 추가로 제한하지 않습니다.</param>
        /// <param name="phases">수신할 입력 단계의 비트 조합입니다.</param>
        /// <param name="target">대상 엔티티 필터입니다. 비어 있으면 모든 대상을 받습니다.</param>
        internal void Register(InputListenerScope scope, FixedString64Bytes listenerId, FixedString64Bytes action,
            Action<InputActionEventBufferElement> callback, FixedString64Bytes state,
            InputEventPhase phases, Entity target)
        {
            GetManager();
            if (listenerId.IsEmpty) throw new ArgumentException("리스너 고유 키가 필요합니다.", nameof(listenerId));
            if (action.IsEmpty) throw new ArgumentException("연결할 입력 키가 필요합니다.", nameof(action));
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            if (phases == 0 || (phases & ~InputEventPhase.All) != 0) throw new ArgumentOutOfRangeException(nameof(phases));
            if (scope.LayerId != 0 && !state.IsEmpty && !state.Equals(scope.State))
                throw new ArgumentException("리스너의 상태는 지정한 Override 상태와 같아야 합니다.", nameof(state));
            if (listeners.ContainsKey(listenerId))
                throw new InvalidOperationException($"동일한 입력 리스너 키가 이미 등록됐습니다. {listenerId}");

            var listener = new Listener
            {
                Scope = scope, Id = listenerId, Action = action, State = state,
                Phases = phases, Target = target, Receive = callback
            };
            var key = (scope.LayerId, action);
            if (!routes.TryGetValue(key, out var route)) routes.Add(key, route = new List<Listener>());
            route.Add(listener);
            listeners.Add(listenerId, listener);
            scope.ListenerIds.Add(listenerId);
        }

        /// <summary>한 범위의 리스너만 삭제합니다.</summary>
        /// <param name="scope">삭제할 등록을 소유한 범위입니다.</param>
        internal void Clear(InputListenerScope scope)
        {
            foreach (var id in scope.ListenerIds)
                if (listeners.Remove(id, out var listener)) RemoveRoute(listener);
            scope.ListenerIds.Clear();
        }

        /// <summary>범위를 닫고, 소유한 임시 레이어가 있다면 스택에서 제거합니다.</summary>
        /// <param name="scope">해제할 리스너와 레이어 범위입니다.</param>
        internal void Release(InputListenerScope scope)
        {
            Clear(scope);
            if (disposed || !world.IsCreated || scope.LayerId == 0) return;
            long previous = ActiveLayer;
            if (overrides.Remove(scope)) Publish(Context, previous);
        }

        /// <summary>수집 당시와 동일한 입력 상태에서 일치하는 리스너를 호출합니다.</summary>
        /// <param name="input">Receive 단계에서 꺼낸 ECS 액션 이벤트입니다.</param>
        internal void Dispatch(InputActionEventBufferElement input)
        {
            if (IsMasked) return;
            var context = Context;
            if (input.ContextRevision != context.Revision ||
                !routes.TryGetValue((ActiveLayer, input.Action), out var route)) return;
            if (input.Target != Entity.Null && !world.EntityManager.Exists(input.Target)) return;

            foreach (var listener in route)
                if ((listener.Phases & input.Phase) != 0 &&
                    (listener.State.IsEmpty || listener.State.Equals(context.ActiveState)) &&
                    (listener.Target == Entity.Null || listener.Target == input.Target))
                    recipients.Add(listener);

            try
            {
                foreach (var listener in recipients)
                {
                    if (IsMasked || Context.Revision != context.Revision) break;
                    if (!listeners.TryGetValue(listener.Id, out var registered) || !ReferenceEquals(registered, listener))
                        continue;
                    try { listener.Receive(input); }
                    catch (Exception error) { Debug.LogException(error); }
                }
            }
            finally { recipients.Clear(); }
        }

        /// <summary>액션 라우팅 목록에서 해당 리스너를 제거합니다.</summary>
        /// <param name="listener">활성 등록에서 제거한 리스너입니다.</param>
        private void RemoveRoute(Listener listener)
        {
            var key = (listener.Scope.LayerId, listener.Action);
            var route = routes[key];
            route.Remove(listener);
            if (route.Count == 0) routes.Remove(key);
        }

        /// <summary>모든 리스너 등록과 임시 레이어 참조를 정리합니다.</summary>
        private void ResetListeners()
        {
            foreach (var listener in listeners.Values) listener.Scope.ListenerIds.Clear();
            listeners.Clear();
            routes.Clear();
            foreach (var scope in overrides) scope.CloseOverride();
            overrides.Clear();
        }

        /// <summary>현재 입력 레이어의 상태를 ECS에 기록하고 이전 레이어의 대기 이벤트를 무효화합니다.</summary>
        /// <param name="data">반영할 기본 상태를 담은 입력 컴포넌트입니다.</param>
        /// <param name="previousLayer">변경 전 활성 레이어 식별자입니다.</param>
        /// <param name="invalidate">상태가 같아도 대기 이벤트를 폐기할지 지정합니다.</param>
        private void Publish(InputContextComponent data, long previousLayer, bool invalidate = false)
        {
            var active = overrides.Count == 0 ? data.BaseState : overrides[^1].State;
            if (invalidate || previousLayer != ActiveLayer || !data.ActiveState.Equals(active)) data.Revision++;
            data.ActiveState = active;
            data.OverrideDepth = overrides.Count;
            GetManager().SetComponentData(ContextEntity, data);
        }

        /// <summary>입력 관리자와 같은 수명으로 실행 중인 엔티티 매니저입니다.</summary>
        /// <returns>현재 입력 월드의 엔티티 매니저입니다.</returns>
        private EntityManager GetManager()
        {
            if (disposed || !world.IsCreated) throw new ObjectDisposedException(nameof(InputManager));
            return world.EntityManager;
        }
    }
}
