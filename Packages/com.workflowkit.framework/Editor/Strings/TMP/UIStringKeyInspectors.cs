using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace WorkflowKit.Strings.Editor
{
    [CustomEditor(typeof(UIConstString))]
    public sealed class UIConstStringInspector : UnityEditor.Editor
    {
        /// <summary>고정 문자열 키, TMP 대상, 설정 인자와 키 선택기를 표시합니다.</summary>
        /// <returns>고정 문구용 Inspector입니다.</returns>
        public override VisualElement CreateInspectorGUI() => StringKeyPicker.Create(serializedObject, "key", true);
    }

    [CustomEditor(typeof(UIStringKey))]
    public sealed class UIStringKeyInspector : UnityEditor.Editor
    {
        /// <summary>동적 포맷 키와 TMP 대상, 키 선택기를 표시합니다.</summary>
        /// <returns>호출형 문구용 Inspector입니다.</returns>
        public override VisualElement CreateInspectorGUI() => StringKeyPicker.Create(serializedObject, "formatKey", false);
    }

    internal static class StringKeyPicker
    {
        /// <summary>언어 에셋을 기준으로 키를 검색하고 선택할 Inspector를 만듭니다.</summary>
        /// <param name="objectData">현재 편집 중인 TMP 연결 컴포넌트입니다.</param>
        /// <param name="keyProperty">해당 컴포넌트가 저장하는 키 필드입니다.</param>
        /// <param name="showArguments">Inspector에서 고정 포맷 인자를 표시할지 지정합니다.</param>
        /// <returns>키 검색과 미리보기를 포함한 Inspector입니다.</returns>
        public static VisualElement Create(SerializedObject objectData, string keyProperty, bool showArguments)
        {
            var root = new VisualElement();
            root.Add(new PropertyField(objectData.FindProperty("target"), "TMP 대상"));
            root.Add(new PropertyField(objectData.FindProperty(keyProperty), "문자열 키"));
            if (showArguments)
            {
                root.Add(new PropertyField(objectData.FindProperty("referenceMode"), "조회 방식"));
                root.Add(new PropertyField(objectData.FindProperty("table"), "표 이름"));
                root.Add(new PropertyField(objectData.FindProperty("tid"), "TID"));
                root.Add(new PropertyField(objectData.FindProperty("field"), "필드"));
                root.Add(new PropertyField(objectData.FindProperty("formatArguments"), "고정 인자"));
            }
            root.Add(new PropertyField(objectData.FindProperty("presentation"), "토큰·폰트 표현"));
            if (showArguments) root.Add(new PropertyField(objectData.FindProperty("writeTarget"), "TMP에 직접 쓰기"));

            var search = new TextField("키 또는 문구 검색");
            var language = new DropdownField("미리보기 언어");
            var keys = new DropdownField("검색 결과");
            var preview = new Label();
            preview.style.whiteSpace = WhiteSpace.Normal;
            var apply = new Button(() =>
            {
                if (string.IsNullOrEmpty(keys.value)) return;
                objectData.Update();
                objectData.FindProperty(keyProperty).stringValue = keys.value;
                if (showArguments) objectData.FindProperty("referenceMode").enumValueIndex = 0;
                objectData.ApplyModifiedProperties();
            }) { text = "선택한 키 적용" };

            StringLanguageAsset[] assets = Array.Empty<StringLanguageAsset>();
            void RenderPreview()
            {
                string key = keys.value;
                if (string.IsNullOrEmpty(key))
                {
                    preview.text = "검색 결과가 없습니다.";
                    return;
                }
                // 표마다 별도 범위를 사용하는 프로젝트도 해당 표만 미리 볼 수 있습니다.
                var matching = assets.FirstOrDefault(asset => asset.Entries.Any(row => row.key == key));
                var selected = assets.Where(asset => asset.TableName == matching?.TableName).ToArray();
                string fallback = selected.Any(asset => asset.LanguageCode == "KO") ? "KO" : selected.FirstOrDefault()?.LanguageCode;
                try
                {
                    var catalog = new StringLanguageCatalog(selected, fallback);
                    preview.text = catalog.TryGet(key, language.value ?? fallback, out string text) ? text : "";
                }
                catch (Exception error) { preview.text = error.Message; }
            }
            void RenderKeys()
            {
                string current = keys.value ?? objectData.FindProperty(keyProperty).stringValue;
                string query = search.value?.Trim() ?? "";
                var found = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var asset in assets)
                {
                    foreach (var entry in asset.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.key)) continue;
                        if (entry.key.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            (entry.value ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                            found.Add(entry.key);
                    }
                }
                keys.choices = found.ToList();
                keys.SetValueWithoutNotify(found.Contains(current) ? current : keys.choices.FirstOrDefault());
                apply.SetEnabled(keys.choices.Count > 0);
                RenderPreview();
            }
            void Reload()
            {
                assets = AssetDatabase.FindAssets("t:StringLanguageAsset", new[] { "Assets" })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<StringLanguageAsset>)
                    .Where(asset => asset != null).ToArray();
                language.choices = assets.Select(asset => asset.LanguageCode)
                    .Distinct(StringComparer.Ordinal).OrderBy(code => code, StringComparer.Ordinal).ToList();
                if (!language.choices.Contains(language.value))
                    language.SetValueWithoutNotify(language.choices.Contains("KO") ? "KO" : language.choices.FirstOrDefault());
                RenderKeys();
            }

            search.RegisterValueChangedCallback(_ => RenderKeys());
            keys.RegisterValueChangedCallback(_ => RenderPreview());
            language.RegisterValueChangedCallback(_ => RenderPreview());
            root.Add(search);
            root.Add(language);
            root.Add(keys);
            root.Add(preview);
            root.Add(apply);
            root.Add(new Button(Reload) { text = "문자열 에셋 새로고침" });
            root.Add(new Button(() =>
            {
                string key = objectData.FindProperty(keyProperty).stringValue;
                if (string.IsNullOrEmpty(key)) return;
                var results = new List<UnityEngine.Object>();
                foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    if (prefab != null && (prefab.GetComponentsInChildren<UIConstString>(true).Any(binding => binding.ReferenceMode == StringReferenceMode.Key && binding.Key == key) ||
                        prefab.GetComponentsInChildren<UIStringKey>(true).Any(binding => binding.FormatKey == key)))
                        results.Add(prefab);
                }
                foreach (var binding in UnityEngine.Object.FindObjectsByType<UIConstString>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (binding.ReferenceMode == StringReferenceMode.Key && binding.Key == key && binding.gameObject.scene.IsValid()) results.Add(binding.gameObject);
                foreach (var binding in UnityEngine.Object.FindObjectsByType<UIStringKey>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (binding.FormatKey == key && binding.gameObject.scene.IsValid()) results.Add(binding.gameObject);
                if (results.Count > 0) Selection.objects = results.Distinct().ToArray();
                else preview.text = "이 키를 쓰는 프리팹 또는 열린 씬의 오브젝트가 없습니다.";
            }) { text = "키 사용처 선택" });
            Reload();
            return root;
        }
    }
}
