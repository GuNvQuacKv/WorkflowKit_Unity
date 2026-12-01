using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace WorkflowKit.AI
{
    public struct AiRequestBufferElement : IBufferElementData
    {
        public Entity Actor;
        public Entity Target;
        public float3 LastKnownPosition;
        public uint ContextFlags;
    }

    public struct AiDecisionComponent : IComponentData
    {
        public Entity Target;
        public float3 DesiredVelocity;
        public FixedString64Bytes Action;
    }

    public interface IAiDecisionPolicy
    {
        /// <summary>감지 정보에서 캐릭터의 다음 의도를 결정합니다.</summary>
        /// <param name="request">액터와 타깃의 관찰 정보입니다.</param>
        /// <returns>이동 속도, 타깃과 실행할 행동을 담은 결과입니다.</returns>
        AiDecisionComponent Decide(in AiRequestBufferElement request);
    }
}
