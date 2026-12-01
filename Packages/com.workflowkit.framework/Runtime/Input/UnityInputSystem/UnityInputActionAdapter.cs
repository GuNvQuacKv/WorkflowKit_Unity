using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine.InputSystem;

namespace WorkflowKit.Input
{
    /// <summary>프로젝트의 Unity InputAction 콜백을 ECS에서 처리할 공통 입력 이벤트로 복사합니다.</summary>
    /// <remarks>
    /// 프로젝트 InputActionAsset에서 키, 패드, 터치의 바인딩과 값 타입을 정의합니다.
    /// 모듈 등록 뒤 InputManager로 이 어댑터를 생성하고, Bind에 액션 이름과 값 변환 함수를 전달합니다.
    /// Enable과 Disable은 InputActionMap 또는 PlayerInput을 소유한 프로젝트에서 제어합니다.
    /// 어댑터는 Dispose할 때 자신이 등록한 콜백을 모두 해제합니다.
    /// </remarks>
    public sealed class UnityInputActionAdapter : IDisposable
    {
        private sealed class Binding
        {
            public InputAction Action;
            public Action<InputAction.CallbackContext> Receive;
        }

        private readonly InputManager input;
        private readonly Dictionary<FixedString64Bytes, Binding> bindings = new();
        private bool disposed;

        /// <summary>공통 입력 큐를 소유한 월드의 관리자를 연결합니다.</summary>
        /// <param name="input">Unity 액션을 ECS 이벤트로 받을 입력 관리자입니다.</param>
        public UnityInputActionAdapter(InputManager input)
        {
            this.input = input ?? throw new ArgumentNullException(nameof(input));
        }

        /// <summary>프로젝트의 키 또는 InputAction 한 개를 공통 입력 키에 연결합니다.</summary>
        /// <param name="action">프로젝트가 활성화와 비활성화를 맡는 InputAction입니다.</param>
        /// <param name="actionKey">리스너 등록에서 같은 값으로 사용하는 고유 액션 키입니다.</param>
        /// <param name="readValue">콜백 안에서 버튼, 축 또는 벡터 값을 float4로 복사하는 함수입니다.</param>
        /// <param name="getTarget">입력 관리자와 같은 월드의 대상 엔티티를 구하는 함수입니다. 비우면 공용 입력으로 보냅니다.</param>
        /// <param name="phases">ECS 큐로 복사할 입력 단계의 비트 조합입니다.</param>
        public void Bind(InputAction action, FixedString64Bytes actionKey,
            Func<InputAction.CallbackContext, float4> readValue, Func<Entity> getTarget = null,
            InputEventPhase phases = InputEventPhase.All)
        {
            if (disposed) throw new ObjectDisposedException(nameof(UnityInputActionAdapter));
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (actionKey.IsEmpty) throw new ArgumentException("공통 입력 키를 지정해 주세요.", nameof(actionKey));
            if (readValue == null) throw new ArgumentNullException(nameof(readValue));
            if (phases == 0 || (phases & ~InputEventPhase.All) != 0) throw new ArgumentOutOfRangeException(nameof(phases));

            var binding = new Binding { Action = action, Receive = Capture };
            bindings.Add(actionKey, binding);
            action.started += binding.Receive;
            action.performed += binding.Receive;
            action.canceled += binding.Receive;

            // Unity 콜백을 벗어나기 전에 필요한 값을 복사합니다.
            void Capture(InputAction.CallbackContext context)
            {
                InputEventPhase phase = context.phase switch
                {
                    InputActionPhase.Started => InputEventPhase.Started,
                    InputActionPhase.Performed => InputEventPhase.Performed,
                    InputActionPhase.Canceled => InputEventPhase.Canceled,
                    _ => 0
                };
                if (input.IsMasked || (phase & phases) == 0) return;

                input.TryEnqueue(new InputActionEventBufferElement
                {
                    Action = actionKey,
                    Phase = phase,
                    Value = readValue(context),
                    Target = getTarget == null ? Entity.Null : getTarget(),
                    DeviceId = context.control?.device.deviceId ?? 0,
                    TimeSeconds = context.time
                });
            }
        }

        /// <summary>지정한 액션 키에 연결한 Unity 콜백을 해제합니다.</summary>
        /// <param name="actionKey">Bind 호출에 사용한 공통 입력 키입니다.</param>
        /// <returns>이 어댑터의 연결을 제거했으면 참입니다.</returns>
        public bool Unbind(FixedString64Bytes actionKey)
        {
            if (!bindings.Remove(actionKey, out var binding)) return false;
            Detach(binding);
            return true;
        }

        /// <summary>어댑터가 연결한 모든 액션의 구독을 해제합니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var binding in bindings.Values) Detach(binding);
            bindings.Clear();
        }

        /// <summary>한 액션에 등록했던 단계별 콜백을 해제합니다.</summary>
        /// <param name="binding">Unity 액션과 구독 함수의 연결입니다.</param>
        private static void Detach(Binding binding)
        {
            binding.Action.started -= binding.Receive;
            binding.Action.performed -= binding.Receive;
            binding.Action.canceled -= binding.Receive;
        }
    }
}
