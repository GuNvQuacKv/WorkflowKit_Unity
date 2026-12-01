using Unity.Entities;
using UnityEngine;

namespace WorkflowKit.Core
{
    /// <summary>각 프레임의 게임 시간을 월드 싱글톤에 한 번 누적합니다.</summary>
    [DisableAutoCreation]
    internal partial struct GameTimeSystem : ISystem
    {
        private GameTickAccumulator accumulator;
        private int previousFrame;

        /// <summary>앱 시간 엔티티가 준비된 뒤에 실행되도록 합니다.</summary>
        /// <param name="state">시스템이 속한 ECS 월드 상태입니다.</param>
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<GameTimeComponent>();
            previousFrame = -1;
        }

        /// <summary>현재 렌더 프레임의 경과 시간을 앱 틱에 더합니다.</summary>
        /// <param name="state">프레임을 실행하는 ECS 시스템 상태입니다.</param>
        public void OnUpdate(ref SystemState state)
        {
            int frame = Time.frameCount;
            if (previousFrame == frame) return;
            previousFrame = frame;

            long elapsed = accumulator.Advance(Time.deltaTime);
            if (elapsed == 0) return;
            var time = SystemAPI.GetSingletonRW<GameTimeComponent>();
            ref var clock = ref time.ValueRW;
            clock.Tick += System.Math.Min(elapsed, long.MaxValue - clock.Tick);
        }
    }
}
