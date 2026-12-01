using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace WorkflowKit.UI
{
    /// <summary>Animator Trigger로 화면 연출을 시작하고 클립 이벤트에서 완료를 받습니다.</summary>
    public sealed class AnimatorUIAnimation : BaseUIAnimation
    {
        [SerializeField] private Animator animator;
        [SerializeField] private string openTrigger = "Open";
        [SerializeField] private string closeTrigger = "Hide";
        [SerializeField] private bool useUnscaledTime = true;
        [SerializeField, Min(0.01f)] private float timeoutSeconds = 5f;

        private UIAnimationPhase playingPhase;
        private bool isPlaying;
        private bool completed;

        /// <summary>Trigger를 설정하고 Animator 클립의 완료 이벤트를 기다립니다.</summary>
        /// <param name="phase">재생할 열기 또는 닫기 단계입니다. 대응 Trigger가 비어 있으면 즉시 끝납니다.</param>
        /// <param name="cancellation">연출을 중단할 때 사용하는 취소입니다.</param>
        /// <returns>완료 이벤트를 받거나 설정된 제한 시간에 실패하는 작업입니다.</returns>
        public override async Task PlayAsync(UIAnimationPhase phase, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            string trigger = phase == UIAnimationPhase.Open ? openTrigger : closeTrigger;
            if (string.IsNullOrWhiteSpace(trigger)) return;
            if (animator == null || !animator.isActiveAndEnabled)
                throw new InvalidOperationException("화면 연출을 재생할 Animator를 확인해 주세요.");
            if (isPlaying) throw new InvalidOperationException("화면 연출이 이미 실행 중입니다.");

            var previousMode = animator.updateMode;
            var endsAt = Time.realtimeSinceStartupAsDouble + Math.Max(0.01f, timeoutSeconds);
            string opposite = phase == UIAnimationPhase.Open ? closeTrigger : openTrigger;
            playingPhase = phase;
            completed = false;
            isPlaying = true;
            try
            {
                if (useUnscaledTime) animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                if (!string.IsNullOrWhiteSpace(opposite)) animator.ResetTrigger(opposite);
                animator.SetTrigger(trigger);
                while (!completed)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (Time.realtimeSinceStartupAsDouble >= endsAt)
                        throw new TimeoutException($"화면 연출 완료 이벤트를 받지 못했습니다. {name} ({phase})");
                    await Task.Yield();
                }
            }
            finally
            {
                isPlaying = false;
                if (animator != null) animator.updateMode = previousMode;
            }
        }

        /// <summary>열기 클립의 프로젝트 지정 타이밍에서 Animation Event로 호출합니다.</summary>
        public void CompleteOpen()
        {
            if (isPlaying && playingPhase == UIAnimationPhase.Open) completed = true;
        }

        /// <summary>닫기 클립의 프로젝트 지정 타이밍에서 Animation Event로 호출합니다.</summary>
        public void CompleteClose()
        {
            if (isPlaying && playingPhase == UIAnimationPhase.Close) completed = true;
        }
    }
}
