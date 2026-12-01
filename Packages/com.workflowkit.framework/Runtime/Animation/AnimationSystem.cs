using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace WorkflowKit.Animation
{
    public struct AnimationPlaybackComponent : IComponentData
    {
        public float Time;
        public float FramesPerSecond;
        public float Speed;
        public int FrameCount;
        public int Frame;
        public bool Loop;
    }

    [DisableAutoCreation, BurstCompile]
    public partial struct AnimationSystem : ISystem
    {
        /// <summary>애니메이션 시간 갱신을 병렬로 예약합니다.</summary>
        /// <param name="state">현재 틱과 잡 의존성을 제공하는 시스템 상태입니다.</param>
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new UpdatePlayback { DeltaTime = SystemAPI.Time.DeltaTime }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        private partial struct UpdatePlayback : IJobEntity
        {
            public float DeltaTime;

            /// <summary>재생의 반복 또는 마지막 프레임 처리와 현재 표시 프레임을 계산합니다.</summary>
            /// <param name="playback">갱신할 애니메이션 상태입니다.</param>
            private void Execute(ref AnimationPlaybackComponent playback)
            {
                float fps = playback.FramesPerSecond;
                if (playback.FrameCount < 1 || fps <= 0 || !math.isfinite(fps)) return;
                float duration = playback.FrameCount / fps;
                float next = playback.Time + math.max(0, playback.Speed) * DeltaTime;
                if (duration <= 0 || !math.isfinite(duration) || !math.isfinite(next)) return;

                playback.Time = playback.Loop
                    ? math.fmod(math.max(0, next), duration)
                    : math.clamp(next, 0, duration);
                playback.Frame = math.min((int)(playback.Time * fps), playback.FrameCount - 1);
            }
        }
    }
}
