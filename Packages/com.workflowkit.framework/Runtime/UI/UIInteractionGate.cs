using UnityEngine;
using UnityEngine.UI;

namespace WorkflowKit.UI
{
    /// <summary>프로젝트의 모달·입력 정책으로 선택 가능한 UI 범위를 결정합니다.</summary>
    public abstract class UIInteractionGate : MonoBehaviour
    {
        public abstract bool AllowsInteraction(Selectable selectable);
    }
}
