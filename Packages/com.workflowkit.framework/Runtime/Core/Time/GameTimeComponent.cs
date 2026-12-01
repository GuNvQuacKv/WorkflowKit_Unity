using System;
using Unity.Entities;

namespace WorkflowKit.Core
{
    /// <summary>앱이 시작된 시점부터 흐른 게임 시간을 담는 월드 싱글톤입니다.</summary>
    public struct GameTimeComponent : IComponentData
    {
        public const int TicksPerSecond = 1000;

        /// <summary>앱에서 사용하는 경과 시간입니다. 한 틱은 1밀리초입니다.</summary>
        public long Tick;
    }

    /// <summary>프레임별 경과 시간을 정수 틱으로 변환하고 1틱 미만의 나머지를 보존합니다.</summary>
    public struct GameTickAccumulator
    {
        private double remainder;

        /// <summary>초 단위의 한 프레임 경과 시간을 틱으로 바꿉니다.</summary>
        /// <param name="deltaSeconds">프레임의 Time.deltaTime 값입니다.</param>
        /// <returns>이번 프레임에 경과한 정수 틱입니다.</returns>
        public long Advance(float deltaSeconds)
        {
            if (deltaSeconds < 0 || float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds))
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
            double total = remainder + (double)deltaSeconds * GameTimeComponent.TicksPerSecond;
            long wholeTicks = checked((long)total);
            remainder = total - wholeTicks;
            return wholeTicks;
        }
    }
}
