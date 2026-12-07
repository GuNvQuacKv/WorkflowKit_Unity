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
    }
}
