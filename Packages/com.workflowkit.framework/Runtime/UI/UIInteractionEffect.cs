using UnityEngine;

namespace WorkflowKit.UI
{
    /// <summary>버튼 상태와 클릭에 프로젝트의 트윈·머티리얼·사운드 등을 연결합니다.</summary>
    public abstract class UIInteractionEffect : MonoBehaviour
    {
        public abstract void ApplyState(UIInteractionState state, bool instant);
        public virtual void PlayClick() { }
        public virtual void ResetEffect() { }
    }
}
