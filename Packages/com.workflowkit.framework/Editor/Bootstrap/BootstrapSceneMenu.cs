using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WorkflowKit.Bootstrap.Editor
{
    [FilePath("ProjectSettings/WorkflowKitBootstrap.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class BootstrapSceneSettings : ScriptableSingleton<BootstrapSceneSettings>
    {
        [SerializeField] private string sceneGuid;
        [SerializeField] private bool useOnPlay;
        internal bool UseOnPlay => useOnPlay;
        internal bool IsConfigured => !string.IsNullOrEmpty(sceneGuid);
        internal string ScenePath => string.IsNullOrEmpty(sceneGuid) ? null : AssetDatabase.GUIDToAssetPath(sceneGuid);
        internal SceneAsset Scene => string.IsNullOrEmpty(ScenePath) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);

        internal void Configure(SceneAsset scene, bool enabled)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            sceneGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(scene));
            useOnPlay = enabled;
            Save(true);
        }

        internal void SetEnabled(bool enabled)
        {
            useOnPlay = enabled;
            Save(true);
        }
    }

    /// <summary>Unity 에디터의 플레이 시작 씬을 프로젝트 부트스트랩 씬으로 연결합니다.</summary>
    [InitializeOnLoad]
    internal static class BootstrapSceneMenu
    {
        private const string StartMenu = "Tools/WorkflowKit/Start Bootstrap Scene";
        private const string ToggleMenu = "Tools/WorkflowKit/Bootstrap/Use Bootstrap Scene On Play";

        static BootstrapSceneMenu() => EditorApplication.delayCall += Apply;

        [MenuItem("Tools/WorkflowKit/Bootstrap/Use Selected Scene")]
        private static void UseSelectedScene()
        {
            var scene = Selection.activeObject as SceneAsset;
            if (scene == null)
            {
                EditorUtility.DisplayDialog("WorkflowKit", "Project 창에서 부트스트랩 씬 에셋을 선택하세요.", "확인");
                return;
            }
            BootstrapSceneSettings.instance.Configure(scene, true);
            Apply();
        }

        [MenuItem(ToggleMenu)]
        private static void Toggle()
        {
            var settings = BootstrapSceneSettings.instance;
            if (!settings.UseOnPlay && settings.Scene == null)
            {
                EditorUtility.DisplayDialog("WorkflowKit", "먼저 사용할 부트스트랩 씬을 선택하세요.", "확인");
                return;
            }
            settings.SetEnabled(!settings.UseOnPlay);
            Apply();
        }

        [MenuItem(ToggleMenu, true)]
        private static bool ValidateToggle()
        {
            Menu.SetChecked(ToggleMenu, BootstrapSceneSettings.instance.UseOnPlay);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        [MenuItem(StartMenu)]
        private static void StartBootstrapScene()
        {
            var settings = BootstrapSceneSettings.instance;
            if (settings.Scene == null)
            {
                EditorUtility.DisplayDialog("WorkflowKit", "먼저 Project 창에서 씬을 선택하고 Use Selected Scene을 실행하세요.", "확인");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            settings.SetEnabled(true);
            Apply();
            EditorApplication.isPlaying = true;
        }

        [MenuItem(StartMenu, true)]
        private static bool ValidateStart() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("Tools/WorkflowKit/Bootstrap/Create Bootstrap Scene")]
        private static void CreateBootstrapScene()
        {
            string path = EditorUtility.SaveFilePanelInProject("부트스트랩 씬 만들기", "Bootstrap", "unity", "저장 위치를 선택하세요.");
            if (string.IsNullOrEmpty(path)) return;
            if (AssetDatabase.LoadMainAssetAtPath(path) != null || System.IO.File.Exists(path))
            {
                EditorUtility.DisplayDialog("WorkflowKit", "기존 파일을 덮어쓰지 않습니다. 다른 위치를 선택하세요.", "확인");
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var root = new GameObject("WorkflowBootstrap");
                SceneManager.MoveGameObjectToScene(root, scene);
                root.AddComponent<WorkflowBootstrap>();
                if (!EditorSceneManager.SaveScene(scene, path)) throw new InvalidOperationException("부트스트랩 씬을 저장하지 못했습니다.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (asset == null) throw new InvalidOperationException("생성한 부트스트랩 씬을 찾을 수 없습니다.");
            BootstrapSceneSettings.instance.Configure(asset, true);
            Apply();
            Selection.activeObject = asset;
        }

        internal static void Apply()
        {
            var settings = BootstrapSceneSettings.instance;
            var scene = settings.Scene;
            if (settings.UseOnPlay)
            {
                if (scene == null)
                {
                    Debug.LogWarning("WorkflowKit 부트스트랩 씬을 찾을 수 없습니다. 씬을 다시 선택하세요.");
                    return;
                }
                EditorSceneManager.playModeStartScene = scene;
            }
            else if (scene != null && EditorSceneManager.playModeStartScene == scene)
                EditorSceneManager.playModeStartScene = null;
        }
    }

    /// <summary>설정한 부트스트랩 씬이 플레이어 빌드의 첫 활성 씬인지 검사합니다.</summary>
    public sealed class BootstrapSceneBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report)
        {
            var settings = BootstrapSceneSettings.instance;
            if (!settings.IsConfigured) return;
            if (settings.Scene == null) throw new BuildFailedException("WorkflowKit 부트스트랩 씬이 없습니다.");
            BootstrapBuildPolicy.Validate(settings.ScenePath, EditorBuildSettings.scenes);
        }
    }

    public static class BootstrapBuildPolicy
    {
        /// <summary>비활성 씬을 제외한 첫 빌드 씬이 부트스트랩인지 확인합니다.</summary>
        public static void Validate(string bootstrapPath, IEnumerable<EditorBuildSettingsScene> scenes)
        {
            if (string.IsNullOrWhiteSpace(bootstrapPath)) throw new BuildFailedException("WorkflowKit 부트스트랩 씬이 없습니다.");
            string first = scenes?.FirstOrDefault(scene => scene != null && scene.enabled)?.path;
            if (!string.Equals(first, bootstrapPath, StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("WorkflowKit 부트스트랩 씬을 Build Settings의 첫 활성 씬으로 지정하세요.");
        }
    }
}
