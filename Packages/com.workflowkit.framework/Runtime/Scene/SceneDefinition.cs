using System;
using UnityEngine;
using WorkflowKit.Core;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace WorkflowKit.Scene
{
    /// <summary>씬을 로드하기 전에 적용할 수명 정책입니다.</summary>
    public enum SceneLifetime : byte { Unspecified, Transition, Override }

    /// <summary>프로젝트가 로드 전에 참조하는 Unity 씬 경로와 수명 정책입니다.</summary>
    [Serializable]
    public struct SceneDefinition
    {
        [SerializeField] private string scene;
        [SerializeField] private SceneLifetime lifetime;

        public string Path => scene;
        public SceneLifetime Lifetime => lifetime == SceneLifetime.Unspecified ? SceneLifetime.Transition : lifetime;

        /// <summary>씬과 기본 수명 정책을 설정합니다.</summary>
        /// <param name="scene">Unity 씬 이름 또는 에셋 경로입니다.</param>
        /// <param name="lifetime">전환으로 교체할지 Override로 이전 씬을 보존할지 지정합니다.</param>
        public SceneDefinition(string scene, SceneLifetime lifetime = SceneLifetime.Transition)
        {
            this.scene = scene;
            this.lifetime = lifetime;
        }

        /// <summary>씬 이름과 에셋 경로를 Unity 로드 형식에 맞춥니다.</summary>
        /// <returns>요청에 등록할 씬 이름 또는 경로입니다.</returns>
        internal string NormalizePath() => ProjectPath.Normalize(scene?.Trim());

        /// <summary>입력한 씬 이름 또는 경로가 로드된 Unity 씬에 해당하는지 확인합니다.</summary>
        /// <param name="scene">비교할 Unity 씬입니다.</param>
        /// <param name="path">정규화한 씬 이름 또는 경로입니다.</param>
        /// <returns>같은 씬이면 참입니다.</returns>
        internal static bool Matches(UnityScene scene, string path)
        {
            return Matches(string.IsNullOrEmpty(scene.path) ? scene.name : scene.path, path);
        }

        /// <summary>ECS에 저장한 씬 경로를 로드 요청 경로와 비교합니다.</summary>
        /// <param name="scenePath">로드된 씬의 에셋 경로 또는 이름입니다.</param>
        /// <param name="path">요청된 에셋 경로 또는 이름입니다.</param>
        /// <returns>동일한 씬의 이름 또는 경로이면 참입니다.</returns>
        internal static bool Matches(string scenePath, string path)
        {
            return string.Equals(path, scenePath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, System.IO.Path.GetFileNameWithoutExtension(scenePath), StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path + ".unity", scenePath, StringComparison.OrdinalIgnoreCase);
        }
    }
}
