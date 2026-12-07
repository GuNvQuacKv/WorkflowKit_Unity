using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WorkflowKit.UI
{
    public enum UIInteractionState { Normal, Hover, Pressed, Selected, Disabled }

    /// <summary>UGUI 선택 상태를 프로젝트가 지정한 Animator 트리거로 전달합니다.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    [AddComponentMenu("WorkflowKit/UI Interaction Feedback")]
    public sealed class UIInteractionFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Animator animator;
        [SerializeField] private string normalTrigger = "Normal";
        [SerializeField] private string hoverTrigger = "Hover";
        [SerializeField] private string pressedTrigger = "Pressed";
        [SerializeField] private string selectedTrigger = "Selected";
        [SerializeField] private string disabledTrigger = "Disabled";
        [SerializeField] private string clickTrigger = "Click";
        private readonly HashSet<int> hoveredPointers = new();
        private readonly HashSet<int> pressedPointers = new();
        private bool selected;
        private bool hasState;

        public UIInteractionState State { get; private set; }
        public event Action<UIInteractionState> StateChanged;

        private void Reset()
        {
            button = GetComponent<Button>();
            animator = GetComponent<Animator>();
        }

        private void OnEnable()
        {
            if (button == null) button = GetComponent<Button>();
            if (animator == null) animator = GetComponent<Animator>();
            if (button != null) button.onClick.AddListener(PlayClick);
            selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            RefreshState();
        }

        private void OnDisable()
        {
            if (button != null) button.onClick.RemoveListener(PlayClick);
            hoveredPointers.Clear();
            pressedPointers.Clear();
            selected = false;
            hasState = false;
        }

        private void LateUpdate() => RefreshState();

        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            hoveredPointers.Clear();
            pressedPointers.Clear();
            RefreshState();
        }

        public void OnPointerEnter(PointerEventData data) { hoveredPointers.Add(data.pointerId); RefreshState(); }
        public void OnPointerExit(PointerEventData data) { hoveredPointers.Remove(data.pointerId); RefreshState(); }
        public void OnPointerDown(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) pressedPointers.Add(data.pointerId);
            RefreshState();
        }
        public void OnPointerUp(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) pressedPointers.Remove(data.pointerId);
            RefreshState();
        }
        public void OnSelect(BaseEventData data) { selected = true; RefreshState(); }
        public void OnDeselect(BaseEventData data) { selected = false; RefreshState(); }

        /// <summary>Button과 CanvasGroup의 상호작용 상태를 반영합니다.</summary>
        public void RefreshState()
        {
            var next = button == null || !button.isActiveAndEnabled || !button.IsInteractable()
                ? UIInteractionState.Disabled
                : pressedPointers.Count > 0 ? UIInteractionState.Pressed
                : hoveredPointers.Count > 0 ? UIInteractionState.Hover
                : selected ? UIInteractionState.Selected : UIInteractionState.Normal;
            if (next == UIInteractionState.Disabled) pressedPointers.Clear();
            if (hasState && State == next) return;
            State = next;
            hasState = true;
            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
            {
                ResetTrigger(normalTrigger);
                ResetTrigger(hoverTrigger);
                ResetTrigger(pressedTrigger);
                ResetTrigger(selectedTrigger);
                ResetTrigger(disabledTrigger);
                string trigger = next switch
                {
                    UIInteractionState.Hover => hoverTrigger,
                    UIInteractionState.Pressed => pressedTrigger,
                    UIInteractionState.Selected => selectedTrigger,
                    UIInteractionState.Disabled => disabledTrigger,
                    _ => normalTrigger
                };
                if (!string.IsNullOrWhiteSpace(trigger)) animator.SetTrigger(trigger);
            }
            StateChanged?.Invoke(next);
        }

        private void PlayClick()
        {
            if (button != null && button.IsInteractable() && animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null &&
                !string.IsNullOrWhiteSpace(clickTrigger)) animator.SetTrigger(clickTrigger);
        }

        private void ResetTrigger(string trigger)
        {
            if (!string.IsNullOrWhiteSpace(trigger)) animator.ResetTrigger(trigger);
        }
    }
}
