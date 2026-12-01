using Unity.Collections;
using Unity.Entities;
using WorkflowKit.Core;

namespace WorkflowKit.Animation
{
    public struct AnimationRequestBufferElement : IBufferElementData
    {
        public Entity Target;
        public FixedString64Bytes State;
        public float BlendSeconds;
        public float Speed;
    }

    public interface IAnimationBackend
    {
        /// <summary>지정 엔티티의 표시 객체에 재생 상태를 적용합니다.</summary>
        /// <param name="request">재생 상태 키와 전환 시간을 담은 요청입니다.</param>
        void Apply(in AnimationRequestBufferElement request);
    }

    public sealed class AnimationModule : IFrameworkModule
    {
        private readonly IAnimationBackend backend;

        /// <summary>ECS 재생 계산과 선택한 표시 구현을 연결합니다.</summary>
        /// <param name="backend">재생 명령을 받을 표시 구현입니다.</param>
        public AnimationModule(IAnimationBackend backend = null)
        {
            this.backend = backend;
        }

        /// <summary>재생 잡과 선택된 표시 명령 큐를 지정한 월드에 등록합니다.</summary>
        /// <param name="context">애니메이션을 처리할 월드 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            context.AddSystem<AnimationSystem>(FrameworkPhase.Resolve);
            if (backend != null)
                context.AddQueue<AnimationRequestBufferElement>(FrameworkPhase.Present, request => backend.Apply(in request));
        }
    }
}
