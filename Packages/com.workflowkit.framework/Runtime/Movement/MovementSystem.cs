using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace WorkflowKit.Movement
{
    public struct MovementIntentComponent : IComponentData
    {
        public float3 Velocity;
    }

    [DisableAutoCreation, BurstCompile]
    public partial struct MovementSystem : ISystem
    {
        /// <summary>고정 틱 간격으로 이동 의도가 있는 엔티티의 위치를 갱신합니다.</summary>
        /// <param name="state">현재 시스템의 잡 의존성입니다.</param>
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new Integrate { DeltaTime = SystemAPI.Time.DeltaTime }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        private partial struct Integrate : IJobEntity
        {
            public float DeltaTime;

            /// <summary>엔티티 하나의 위치에 이번 틱의 이동 거리를 더합니다.</summary>
            /// <param name="transform">갱신할 위치입니다.</param>
            /// <param name="intent">이번 틱의 희망 속도입니다.</param>
            private void Execute(ref LocalTransform transform, in MovementIntentComponent intent)
            {
                transform.Position += intent.Velocity * DeltaTime;
            }
        }
    }
}
