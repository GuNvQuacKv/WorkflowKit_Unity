using UnityEngine;
using UnityEngine.SceneManagement;

namespace WorkflowKit.Scene
{
    public interface ISceneLoader
    {
        /// <summary>씬의 비동기 로딩을 시작합니다.</summary>
        /// <param name="request">씬 이름이나 경로와 로드 모드입니다.</param>
        /// <returns>성공 시 진행을 조회할 작업이며, 요청을 거절하면 null입니다.</returns>
        AsyncOperation BeginLoad(in SceneRequestBufferElement request);
    }

    public sealed class UnitySceneLoader : ISceneLoader
    {
        /// <summary>빌드 목록에 있는 씬을 Unity 씬 매니저에서 로드합니다.</summary>
        /// <param name="request">씬의 이름과 단일 또는 추가 로드 방식입니다.</param>
        /// <returns>로드 진행 상태를 제공하는 작업입니다.</returns>
        public AsyncOperation BeginLoad(in SceneRequestBufferElement request)
        {
            if (request.Scene.IsEmpty || !Application.CanStreamedLevelBeLoaded(request.Scene.ToString())) return null;
            return SceneManager.LoadSceneAsync(request.Scene.ToString(), request.Mode);
        }
    }
}
