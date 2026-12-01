using Unity.Entities;
using Unity.Mathematics;

namespace WorkflowKit.Physics
{
    /// <summary>대상 월드의 좌표계로 표현한 레이 또는 구형 캐스트입니다.</summary>
    public struct CollisionRequestBufferElement : IBufferElementData
    {
        public Entity ReplyTo;
        public float3 Origin;
        public float3 Direction;
        public float Distance;
        public float Radius;
        public uint LayerMask;
    }

    public struct CollisionResultComponent : IComponentData
    {
        public bool Hit;
        public Entity HitEntity;
        public float3 Position;
        public float3 Normal;
        public float Distance;
    }

    public interface IPhysicsBackend
    {
        /// <summary>요청의 범위와 레이어에 맞는 충돌을 계산합니다.</summary>
        /// <param name="request">질의 형상, 거리, 좌표를 담은 요청입니다.</param>
        /// <returns>충돌 결과입니다.</returns>
        CollisionResultComponent Cast(in CollisionRequestBufferElement request);
    }
}
