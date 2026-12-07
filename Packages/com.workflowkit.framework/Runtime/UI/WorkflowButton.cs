using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WorkflowKit.UI
{
    /// <summary>논리 선택, 드래그 후 클릭 방지와 선택적인 클릭 지연을 제공하는 UGUI 버튼입니다.</summary>
    [AddComponentMenu("WorkflowKit/Workflow Button")]
    public class WorkflowButton : Button
    {
        [SerializeField] private bool logicalSelected;
        [SerializeField] private bool ignoreDragClicks = true;
        [SerializeField, Min(0)] private float pointerClickDelay;
        [SerializeField] private UIInteractionGate interactionGate;
        [SerializeField] private GameObject normalVisual;
        [SerializeField] private GameObject selectedVisual;
        [SerializeField] private Graphic normalGraphic;
        [SerializeField] private Graphic selectedGraphic;
        private Coroutine pendingClick;

        public bool LogicalSelected => logicalSelected;
        public UIInteractionGate InteractionGate => interactionGate;
        public event Action<bool> LogicalSelectionChanged;
        public event Action ClickAccepted;
        public event Action InteractionChanged;

        public override bool IsInteractable() => base.IsInteractable() &&
            (interactionGate == null || interactionGate.AllowsInteraction(this));

        protected override void OnEnable()
        {
            ApplySelectedVisuals();
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            if (pendingClick != null) StopCoroutine(pendingClick);
            pendingClick = null;
            base.OnDisable();
        }

        public void SetLogicalSelected(bool selected)
        {
            if (logicalSelected == selected) return;
            logicalSelected = selected;
            ApplySelectedVisuals();
            RefreshInteraction();
            LogicalSelectionChanged?.Invoke(selected);
        }

        /// <summary>프로젝트의 모달 또는 입력 차단 정책을 연결합니다.</summary>
        public void BindInteractionGate(UIInteractionGate gate)
        {
            interactionGate = gate;
            RefreshInteraction();
        }

        /// <summary>모달 정책이 변경된 뒤 UGUI의 기본 표시 상태를 다시 적용합니다.</summary>
        public void RefreshInteraction()
        {
            if (IsActive()) DoStateTransition(currentSelectionState, false);
            InteractionChanged?.Invoke();
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (logicalSelected && state != SelectionState.Disabled) state = SelectionState.Selected;
            base.DoStateTransition(state, instant);
        }

        public override void OnPointerClick(PointerEventData eventData)
        {
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left || !IsActive() || !IsInteractable() || pendingClick != null) return;
            if (ignoreDragClicks && IsDrag(eventData)) return;
            ClickAccepted?.Invoke();
            if (!IsActive() || !IsInteractable()) return;
            if (pointerClickDelay > 0) pendingClick = StartCoroutine(InvokePointerClick());
            else base.OnPointerClick(eventData);
        }

        public override void OnSubmit(BaseEventData eventData)
        {
            if (!IsActive() || !IsInteractable() || pendingClick != null) return;
            ClickAccepted?.Invoke();
            if (IsActive() && IsInteractable()) base.OnSubmit(eventData);
        }

        private IEnumerator InvokePointerClick()
        {
            yield return new WaitForSecondsRealtime(pointerClickDelay);
            pendingClick = null;
            if (IsActive() && IsInteractable()) onClick.Invoke();
        }

        private static bool IsDrag(PointerEventData data)
        {
            if (data.dragging) return true;
            var system = EventSystem.current;
            if (system == null) return false;
            float limit = Mathf.Max(0, system.pixelDragThreshold);
            return (data.position - data.pressPosition).sqrMagnitude > limit * limit;
        }

        private void ApplySelectedVisuals()
        {
            if (normalVisual != null && normalVisual != gameObject && normalVisual != selectedVisual)
                normalVisual.SetActive(!logicalSelected);
            if (selectedVisual != null && selectedVisual != gameObject && selectedVisual != normalVisual)
                selectedVisual.SetActive(logicalSelected);
            var graphic = logicalSelected ? selectedGraphic : normalGraphic;
            if (graphic != null) targetGraphic = graphic;
        }
    }
}
