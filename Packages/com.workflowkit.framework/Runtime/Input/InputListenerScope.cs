using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;

namespace WorkflowKit.Input
{
    /// <summary>화면, 씬, 기능이 등록한 입력 리스너를 함께 해제하는 수명 범위입니다.</summary>
    /// <remarks>씬의 ModuleRegistry.Services에 소유 서비스로 등록하면 씬 범위를 닫을 때 함께 해제됩니다.</remarks>
    public sealed class InputListenerScope : IDisposable
    {
        private readonly InputManager manager;
        private bool disposed;

        internal long LayerId { get; }
        internal FixedString64Bytes State { get; }
        internal HashSet<FixedString64Bytes> ListenerIds { get; } = new();

        /// <summary>기본 레이어 또는 임시 Override에 속하는 리스너 범위를 만듭니다.</summary>
        /// <param name="manager">리스너를 소유할 월드의 입력 관리자입니다.</param>
        /// <param name="layerId">0은 기본 레이어입니다. 양수는 임시 레이어 식별자입니다.</param>
        /// <param name="state">임시 레이어가 활성화할 상태입니다.</param>
        internal InputListenerScope(InputManager manager, long layerId = 0, FixedString64Bytes state = default)
        {
            this.manager = manager;
            LayerId = layerId;
            State = state;
        }

        /// <summary>현재 범위에 하나의 키 또는 액션 리스너를 등록합니다.</summary>
        /// <param name="listenerId">이 월드 안에서 활성 등록마다 고유한 키입니다.</param>
        /// <param name="action">입력 소스가 이벤트에 넣는 액션 키입니다.</param>
        /// <param name="callback">ECS Receive에서 호출할 리스너입니다.</param>
        /// <param name="state">허용할 입력 상태입니다. 생략하면 이 레이어의 모든 상태에서 받습니다.</param>
        /// <param name="phases">수신할 입력 단계입니다. 기본값은 Performed입니다.</param>
        /// <param name="target">같은 월드에서 수신할 대상 엔티티입니다. 생략하면 모든 대상을 받습니다.</param>
        public void Register(FixedString64Bytes listenerId, FixedString64Bytes action,
            Action<InputActionEventBufferElement> callback, FixedString64Bytes state = default,
            InputEventPhase phases = InputEventPhase.Performed, Entity target = default)
        {
            if (disposed) throw new ObjectDisposedException(nameof(InputListenerScope));
            manager.Register(this, listenerId, action, callback, state, phases, target);
        }

        /// <summary>이 범위가 소유한 리스너 한 개를 제거합니다.</summary>
        /// <param name="listenerId">등록할 때 사용한 키입니다.</param>
        /// <returns>해당 범위에서 리스너를 제거했으면 참입니다.</returns>
        public bool Unregister(FixedString64Bytes listenerId)
            => ListenerIds.Contains(listenerId) && manager.Unregister(listenerId);

        /// <summary>이 범위가 소유한 리스너를 모두 제거합니다. Override 레이어의 수명은 계속됩니다.</summary>
        public void Clear() => manager.Clear(this);

        /// <summary>리스너를 모두 제거하고 Override 범위이면 이전 레이어로 돌아갑니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            manager.Release(this);
        }

        /// <summary>월드 전체 정리로 닫힌 Override에 다시 등록하지 못하게 표시합니다.</summary>
        internal void CloseOverride() => disposed = true;
    }
}
