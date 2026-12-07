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
        [SerializeField] private UIInteractionEffect[] effects = Array.Empty<UIInteractionEffect>();
        private readonly HashSet<int> hoveredPointers = new();
        private readonly HashSet<int> pressedPointers = new();
        private bool selected;
        private bool hasState;
        private WorkflowButton workflowButton;

        public UIInteractionState State { get; private set; }
        public bool IsHovered => hoveredPointers.Count > 0;
        public bool IsNavigationSelected => selected;
        public bool IsLogicallySelected => workflowButton != null && workflowButton.LogicalSelected;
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
            workflowButton = button as WorkflowButton;
            if (workflowButton != null)
            {
                workflowButton.ClickAccepted += PlayClick;
                workflowButton.LogicalSelectionChanged += OnLogicalSelectionChanged;
                workflowButton.InteractionChanged += RefreshState;
            }
            else if (button != null) button.onClick.AddListener(PlayClick);
            selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            RefreshState();
        }

        private void OnDisable()
        {
            if (workflowButton != null)
            {
                workflowButton.ClickAccepted -= PlayClick;
                workflowButton.LogicalSelectionChanged -= OnLogicalSelectionChanged;
                workflowButton.InteractionChanged -= RefreshState;
            }
            else if (button != null) button.onClick.RemoveListener(PlayClick);
            workflowButton = null;
            hoveredPointers.Clear();
            pressedPointers.Clear();
            selected = false;
            hasState = false;
            foreach (var effect in effects ?? Array.Empty<UIInteractionEffect>())
                if (effect != null) effect.ResetEffect();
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
                : IsLogicallySelected ? UIInteractionState.Selected
                : hoveredPointers.Count > 0 ? UIInteractionState.Hover
                : selected ? UIInteractionState.Selected : UIInteractionState.Normal;
            if (next == UIInteractionState.Disabled) pressedPointers.Clear();
            if (hasState && State == next) return;
            bool instant = !hasState;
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
            foreach (var effect in effects ?? Array.Empty<UIInteractionEffect>())
                if (effect != null && effect.isActiveAndEnabled) effect.ApplyState(next, instant);
            StateChanged?.Invoke(next);
        }

        private void PlayClick()
        {
            if (button == null || !button.isActiveAndEnabled || !button.IsInteractable()) return;
            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null &&
                !string.IsNullOrWhiteSpace(clickTrigger)) animator.SetTrigger(clickTrigger);
            foreach (var effect in effects ?? Array.Empty<UIInteractionEffect>())
                if (effect != null && effect.isActiveAndEnabled) effect.PlayClick();
        }

        private void OnLogicalSelectionChanged(bool value) => RefreshState();

        private void ResetTrigger(string trigger)
        {
            if (!string.IsNullOrWhiteSpace(trigger)) animator.ResetTrigger(trigger);
        }
    }
}
