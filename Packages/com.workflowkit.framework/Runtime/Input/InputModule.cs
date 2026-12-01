using System;
using Unity.Collections;
using Unity.Entities;
using WorkflowKit.Core;

namespace WorkflowKit.Input
{
    /// <summary>ECS 입력 상태, 액션 이벤트 큐와 입력 리스너 관리자를 설치합니다.</summary>
    /// <remarks>
    /// 프로젝트 앱 범위에 InputModule을 등록한 다음 Services.Get&lt;InputManager&gt;()로 연결합니다.
    /// SetState로 프로젝트의 입력 상태를 지정하고, 입력 소스의 값을 TryEnqueue로 제출합니다.
    /// 각 화면이나 기능의 리스너는 CreateScope 또는 PushOverride에서 받은 범위에 등록합니다.
    /// </remarks>
    public sealed class InputModule : IFrameworkModule
    {
        private readonly IInputSource source;
        private readonly int budget;
        private readonly FixedString64Bytes sampleState;

        /// <summary>이벤트 입력에 사용할 공통 모듈을 만듭니다.</summary>
        public InputModule() { }

        /// <summary>기존 ECS 이동·버튼 샘플 소스도 같은 입력 마스크로 처리합니다.</summary>
        /// <param name="source">장치 또는 리플레이에서 입력 상태를 읽는 기존 구현입니다.</param>
        /// <param name="maximumSamplesPerFrame">프레임당 최대 처리 샘플 수입니다.</param>
        public InputModule(IInputSource source, int maximumSamplesPerFrame = 64)
            : this(source, maximumSamplesPerFrame, default) { }

        /// <summary>기존 입력 샘플을 지정한 기본 상태에서만 적용하게 연결합니다.</summary>
        /// <param name="source">이전 InputStateComponent 소비자에 상태를 공급할 구현입니다.</param>
        /// <param name="maximumSamplesPerFrame">프레임당 소비할 최대 샘플 수입니다.</param>
        /// <param name="sampleState">입력 샘플이 활성화될 기본 상태입니다. 비우면 모든 기본 상태에서 적용합니다.</param>
        public InputModule(IInputSource source, int maximumSamplesPerFrame, FixedString64Bytes sampleState)
        {
            if (maximumSamplesPerFrame < 1) throw new ArgumentOutOfRangeException(nameof(maximumSamplesPerFrame));
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            budget = maximumSamplesPerFrame;
            this.sampleState = sampleState;
        }

        /// <summary>현재 월드의 ECS Receive에서 입력 이벤트와 선택적 입력 샘플을 처리하게 연결합니다.</summary>
        /// <param name="context">입력 큐, 상태, 서비스의 수명을 소유할 모듈 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            InputManager input = null;
            var incoming = context.AddQueue<InputActionEventBufferElement>(FrameworkPhase.Receive, sample => input.Dispatch(sample));
            input = new InputManager(context, incoming, "Default");
            context.Services.Register(input, true);
            if (source != null)
            {
                var reader = new InputReader(context.World, input, source, budget, sampleState);
                context.Services.Register(reader, true);
                context.AddTick(FrameworkPhase.Receive, reader.Tick);
            }
        }

        private sealed class InputReader : IDisposable
        {
            private readonly Unity.Entities.World world;
            private readonly InputManager input;
            private readonly IInputSource source;
            private readonly int budget;
            private readonly FixedString64Bytes sampleState;
            private readonly EntityQuery states;
            private bool blocked;

            /// <summary>기존 입력 샘플과 공통 입력 컨텍스트를 연결합니다.</summary>
            /// <param name="world">입력이 적용될 ECS 월드입니다.</param>
            /// <param name="input">입력 레이어와 마스크를 조회할 관리자입니다.</param>
            /// <param name="source">이동과 버튼 상태를 반환하는 소스입니다.</param>
            /// <param name="budget">한 프레임에서 소비할 최대 샘플 수입니다.</param>
            /// <param name="sampleState">정상 처리할 기본 상태입니다. 비어 있으면 상태를 추가로 제한하지 않습니다.</param>
            public InputReader(Unity.Entities.World world, InputManager input, IInputSource source, int budget,
                FixedString64Bytes sampleState)
            {
                this.world = world;
                this.input = input;
                this.source = source;
                this.budget = budget;
                this.sampleState = sampleState;
                states = world.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<InputStateComponent>());
            }

            /// <summary>현재 컨텍스트로 샘플을 필터링하고 차단에 진입하면 저장된 방향과 버튼을 비웁니다.</summary>
            public void Tick()
            {
                var manager = world.EntityManager;
                var context = input.Context;
                bool shouldBlock = input.IsMasked || context.OverrideDepth > 0 ||
                    (!sampleState.IsEmpty && !sampleState.Equals(context.ActiveState));
                if (shouldBlock && !blocked)
                {
                    using var entities = states.ToEntityArray(Allocator.Temp);
                    foreach (var entity in entities)
                    {
                        var state = manager.GetComponentData<InputStateComponent>(entity);
                        manager.SetComponentData(entity, new InputStateComponent { Sequence = state.Sequence });
                    }
                }
                blocked = shouldBlock;

                for (int i = 0; i < budget && source.TryRead(out var target, out var sample); i++)
                    if (!blocked) EcsResults.TryWrite(manager, target, sample);
            }

            /// <summary>입력 샘플러가 만든 ECS 조회를 정리합니다.</summary>
            public void Dispose()
            {
                if (world.IsCreated) states.Dispose();
            }
        }
    }
}
