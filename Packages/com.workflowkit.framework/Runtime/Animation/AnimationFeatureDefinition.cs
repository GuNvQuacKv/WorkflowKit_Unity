using UnityEngine;
using WorkflowKit.Object;

namespace WorkflowKit.Animation
{
    /// <summary>프레임 기반 ECS 재생 상태의 초기값을 지정합니다.</summary>
    [CreateAssetMenu(menuName = "WorkflowKit/Object/Features/Animation", fileName = "AnimationFeature")]
    public sealed class AnimationFeatureDefinition : ObjectFeatureDefinition<AnimationPlaybackComponent>
    {
        [SerializeField, Min(1)] private int frameCount = 1;
        [SerializeField, Min(0)] private float framesPerSecond = 30;
        [SerializeField, Min(0)] private float speed = 1;
        [SerializeField] private bool loop = true;

        protected override AnimationPlaybackComponent CreateInitialData() => new AnimationPlaybackComponent
        {
            FrameCount = frameCount,
            FramesPerSecond = framesPerSecond,
            Speed = speed,
            Loop = loop
        };
    }
}
