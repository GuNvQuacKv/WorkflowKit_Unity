using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace WorkflowKit.Strings.Editor
{
    /// <summary>XLSX 프로필을 선택해 언어별로 파싱하고 C# 문자열 키를 생성합니다.</summary>
    public sealed class StringTablesWindow : EditorWindow
    {
        /// <summary>문자열 워크북 관리 창을 엽니다.</summary>
        [MenuItem("Window/WorkflowKit/Strings/String Tables")]
        private static void Open() => GetWindow<StringTablesWindow>("String Tables");

        /// <summary>프로필 선택, 언어 제한과 파싱 메뉴를 표시합니다.</summary>
        public void CreateGUI()
        {
            var profile = new ObjectField("XLSX 프로필")
            {
                objectType = typeof(XlsxStringImportProfile),
                allowSceneObjects = false,
                value = Selection.activeObject as XlsxStringImportProfile
            };
            var language = new TextField("언어 코드") { tooltip = "비우면 워크북의 모든 언어를 임포트합니다." };
            var status = new Label();
            status.style.whiteSpace = WhiteSpace.Normal;
            var selected = new Button(() => Run(status, () =>
            {
                int count = StringTableImporter.Import((XlsxStringImportProfile)profile.value, language.value).Count;
                return $"언어 에셋 {count}개를 저장했습니다.";
            })) { text = "선택 프로필 임포트" };
            var all = new Button(() => Run(status, () =>
            {
                int count = 0;
                foreach (string guid in AssetDatabase.FindAssets("t:XlsxStringImportProfile", new[] { "Assets" }))
                {
                    var entry = AssetDatabase.LoadAssetAtPath<XlsxStringImportProfile>(AssetDatabase.GUIDToAssetPath(guid));
                    count += StringTableImporter.Import(entry).Count;
                }
                return $"언어 에셋 {count}개를 저장했습니다.";
            })) { text = "모든 프로필 임포트" };
            var generate = new Button(() => Run(status, () => XlsxStringKeyGenerator.Generate((XlsxStringImportProfile)profile.value)))
            { text = "선택 프로필의 C# 키 생성" };
            profile.RegisterValueChangedCallback(change =>
            {
                selected.SetEnabled(change.newValue != null);
                generate.SetEnabled(change.newValue != null);
            });
            selected.SetEnabled(profile.value != null);
            generate.SetEnabled(profile.value != null);
            rootVisualElement.Add(profile);
            rootVisualElement.Add(language);
            rootVisualElement.Add(selected);
            rootVisualElement.Add(all);
            rootVisualElement.Add(generate);
            rootVisualElement.Add(status);
        }

        /// <summary>실행 결과나 수정할 입력을 창에 표시합니다.</summary>
        /// <param name="status">결과를 표시할 레이블입니다.</param>
        /// <param name="action">사용자가 선택한 동작입니다.</param>
        private static void Run(Label status, Func<string> action)
        {
            try { status.text = action(); }
            catch (Exception error) { status.text = error.Message; }
        }
    }
}
