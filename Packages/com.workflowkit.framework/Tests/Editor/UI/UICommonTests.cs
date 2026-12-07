using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WorkflowKit.Bootstrap.Editor;
using WorkflowKit.Strings;
using WorkflowKit.UI;

namespace WorkflowKit.Tests
{
    public sealed class UICommonTests
    {
        [Test]
        public void DynamicStringRefreshesWhenLanguageChangesAndWhenReenabled()
        {
            var ko = ScriptableObject.CreateInstance<StringLanguageAsset>();
            var en = ScriptableObject.CreateInstance<StringLanguageAsset>();
            var go = new GameObject("text", typeof(RectTransform));
            try
            {
                ko.Configure("test", "KO", new[] { new StringLanguageRecord { tid = 1, key = "hp", field = "STR", value = "체력 {0}" } });
                en.Configure("test", "EN", new[] { new StringLanguageRecord { tid = 1, key = "hp", field = "STR", value = "Health {0}" } });
                using var language = new LanguageManager(new[] { ko, en }, "KO", "KO");
                var label = go.AddComponent<TextMeshProUGUI>();
                var binding = go.AddComponent<UIStringKey>();
                binding.Bind(language);
                Assert.IsTrue(binding.SetTextSmart(new StringKey("hp"), TextArg.Raw(5)));
                Assert.AreEqual("체력 5", label.text);
                language.SetLanguage("EN");
                Assert.AreEqual("Health 5", label.text);
                go.SetActive(false);
                language.SetLanguage("KO");
                go.SetActive(true);
                Assert.AreEqual("체력 5", label.text);
                binding.SetTextSmart("literal");
                language.SetLanguage("EN");
                Assert.AreEqual("literal", label.text);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(ko);
                UnityEngine.Object.DestroyImmediate(en);
            }
        }

        [Test]
        public void ButtonFeedbackTracksPointerSelectionAndInteractability()
        {
            var go = new GameObject("button", typeof(RectTransform), typeof(Button));
            try
            {
                var button = go.GetComponent<Button>();
                var feedback = go.AddComponent<UIInteractionFeedback>();
                var pointer = new PointerEventData(null) { pointerId = 1, button = PointerEventData.InputButton.Left };
                feedback.OnPointerEnter(pointer);
                Assert.AreEqual(UIInteractionState.Hover, feedback.State);
                feedback.OnPointerDown(pointer);
                Assert.AreEqual(UIInteractionState.Pressed, feedback.State);
                button.interactable = false;
                feedback.RefreshState();
                Assert.AreEqual(UIInteractionState.Disabled, feedback.State);
                button.interactable = true;
                feedback.RefreshState();
                Assert.AreEqual(UIInteractionState.Hover, feedback.State);
                feedback.OnPointerExit(pointer);
                feedback.OnSelect(new BaseEventData(null));
                Assert.AreEqual(UIInteractionState.Selected, feedback.State);
                feedback.OnDeselect(new BaseEventData(null));
                Assert.AreEqual(UIInteractionState.Normal, feedback.State);
                go.SetActive(false);
                go.SetActive(true);
                Assert.AreEqual(UIInteractionState.Normal, feedback.State);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void BootstrapMustBeFirstEnabledBuildScene()
        {
            var scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Disabled.unity", false),
                new EditorBuildSettingsScene("Assets/Bootstrap.unity", true),
                new EditorBuildSettingsScene("Assets/Game.unity", true)
            };
            Assert.DoesNotThrow(() => BootstrapBuildPolicy.Validate("Assets/Bootstrap.unity", scenes));
            Assert.Throws<BuildFailedException>(() => BootstrapBuildPolicy.Validate("Assets/Game.unity", scenes));
            Assert.Throws<BuildFailedException>(() => BootstrapBuildPolicy.Validate("", scenes));
        }

        [Test]
        public void TextPresentationHandlesNamedTokensAndExternalConstantConsumers()
        {
            var asset = ScriptableObject.CreateInstance<StringLanguageAsset>();
            var presentation = ScriptableObject.CreateInstance<TestTextPresentation>();
            var go = new GameObject("text", typeof(RectTransform));
            try
            {
                asset.Configure("test", "KO", new[] { new StringLanguageRecord { tid = 1, key = "hp", field = "STR", value = "HP {0} {icon}" } });
                using var language = new LanguageManager(new[] { asset }, "KO", "KO");
                var label = go.AddComponent<TextMeshProUGUI>();
                var dynamicText = go.AddComponent<UIStringKey>();
                dynamicText.Bind(language);
                dynamicText.BindPresentation(presentation);
                Assert.IsTrue(dynamicText.SetTextSmart(new StringKey("hp"), TextArg.Raw(7)));
                Assert.AreEqual("HP 7 [icon]", label.text);
                Assert.Greater(presentation.Applied, 0);
                var nested = TextArgNode.Format(TextArg.Raw("{0} {icon}"),
                    TextArg.Sub(TextArgNode.Format(TextArg.Raw("value {0}"), TextArg.Raw(3))));
                Assert.IsTrue(nested.TryResolve(language, presentation, out var nestedValue));
                Assert.AreEqual("value 3 [icon]", nestedValue);

                var constant = go.AddComponent<UIConstString>();
                var data = new SerializedObject(constant);
                data.FindProperty("writeTarget").boolValue = false;
                data.ApplyModifiedPropertiesWithoutUndo();
                constant.Bind(language);
                constant.BindPresentation(presentation);
                constant.SetKey("hp");
                string notified = null;
                constant.ValueChanged += value => notified = value;
                constant.SetArguments(9);
                Assert.IsTrue(constant.TryResolve(out var value));
                Assert.AreEqual("HP 9 [icon]", value);
                Assert.AreEqual(value, notified);
                Assert.AreEqual("HP 7 [icon]", label.text);
                constant.SetTableKey("test", 1, "STR");
                Assert.IsTrue(constant.TryResolve(out value));
                Assert.AreEqual("HP 9 [icon]", value);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(asset);
                UnityEngine.Object.DestroyImmediate(presentation);
            }
        }

        [Test]
        public void LogicalSelectionGateAndDragSuppressionRemainIndependent()
        {
            var eventGo = new GameObject("events", typeof(EventSystem));
            var go = new GameObject("button", typeof(RectTransform), typeof(WorkflowButton));
            try
            {
                var system = eventGo.GetComponent<EventSystem>();
                system.pixelDragThreshold = 5;
                var button = go.GetComponent<WorkflowButton>();
                var gate = go.AddComponent<TestInteractionGate>();
                button.BindInteractionGate(gate);
                var feedback = go.AddComponent<UIInteractionFeedback>();
                var effect = go.AddComponent<TestInteractionEffect>();
                var feedbackData = new SerializedObject(feedback);
                var effects = feedbackData.FindProperty("effects");
                effects.arraySize = 1;
                effects.GetArrayElementAtIndex(0).objectReferenceValue = effect;
                feedbackData.ApplyModifiedPropertiesWithoutUndo();
                var pointer = new PointerEventData(system) { pointerId = 1, button = PointerEventData.InputButton.Left };
                feedback.OnPointerEnter(pointer);
                Assert.Greater(effect.StateChanges, 0);
                button.SetLogicalSelected(true);
                Assert.IsTrue(feedback.IsHovered);
                Assert.IsTrue(feedback.IsLogicallySelected);
                Assert.AreEqual(UIInteractionState.Selected, feedback.State);
                int clicks = 0;
                button.onClick.AddListener(() => clicks++);
                pointer.pressPosition = Vector2.zero;
                pointer.position = new Vector2(20, 0);
                button.OnPointerClick(pointer);
                Assert.AreEqual(0, clicks);
                pointer.position = Vector2.zero;
                button.OnPointerClick(pointer);
                Assert.AreEqual(1, clicks);
                Assert.AreEqual(1, effect.Clicks);
                gate.Allowed = false;
                button.RefreshInteraction();
                Assert.AreEqual(UIInteractionState.Disabled, feedback.State);
                button.OnPointerClick(pointer);
                Assert.AreEqual(1, clicks);
                go.SetActive(false);
                Assert.AreEqual(1, effect.Resets);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(eventGo);
            }
        }

        [Test]
        public void SharedStringReferencesSupportLongChainsAndStopCycles()
        {
            var asset = ScriptableObject.CreateInstance<StringLanguageAsset>();
            try
            {
                var rows = new StringLanguageRecord[13];
                for (int i = 0; i < 12; i++)
                    rows[i] = new StringLanguageRecord { tid = i, key = "key" + i, field = "STR", referenceKey = "key" + (i + 1) };
                rows[12] = new StringLanguageRecord { tid = 12, key = "key12", field = "STR", value = "result" };
                asset.Configure("test", "KR", rows);
                using (var language = new LanguageManager(new[] { asset }, "KR", "KR"))
                    Assert.AreEqual("result", language.Get("key0"));
                rows[12].value = "";
                rows[12].referenceKey = "key0";
                asset.Configure("test", "KR", rows);
                using (var language = new LanguageManager(new[] { asset }, "KR", "KR"))
                    Assert.IsFalse(language.TryGet("key0", out _));
            }
            finally { UnityEngine.Object.DestroyImmediate(asset); }
        }
    }
}
