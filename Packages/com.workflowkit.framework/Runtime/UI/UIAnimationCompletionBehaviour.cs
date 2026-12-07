using UnityEngine;

namespace WorkflowKit.UI
{
    /// <summary>Animator 상태 종료를 화면 열기·닫기 연출 완료에 연결합니다.</summary>
    public sealed class UIAnimationCompletionBehaviour : StateMachineBehaviour
    {
        [SerializeField] private UIAnimationPhase phase;
        [SerializeField] private bool requireCompletedState = true;

        public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (animator == null || (requireCompletedState && stateInfo.normalizedTime < 1f)) return;
            var animation = animator.GetComponentInParent<AnimatorUIAnimation>();
            if (animation == null) return;
            if (phase == UIAnimationPhase.Open) animation.CompleteOpen();
            else animation.CompleteClose();
        }
    }
}
