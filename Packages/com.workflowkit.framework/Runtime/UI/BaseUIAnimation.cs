using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace WorkflowKit.UI
{
    public enum UIAnimationPhase { Open, Close }

    /// <summary>화면 연출의 완료 시점을 정하는 표시 계층입니다.</summary>
    public abstract class BaseUIAnimation : MonoBehaviour
    {
        /// <summary>지정한 화면 연출을 실행하고 완료 타이밍을 반환합니다.</summary>
        /// <param name="phase">재생할 열기 또는 닫기 단계입니다.</param>
        /// <param name="cancellation">닫기나 모듈 종료에서 전달할 취소입니다.</param>
        /// <returns>연출이 끝나면 완료되는 작업입니다.</returns>
        public abstract Task PlayAsync(UIAnimationPhase phase, CancellationToken cancellation);
    }
}
