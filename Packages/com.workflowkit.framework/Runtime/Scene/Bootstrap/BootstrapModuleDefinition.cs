using UnityEngine;
using WorkflowKit.Core;

namespace WorkflowKit.Bootstrap
{
    /// <summary>프로젝트가 부트스트랩에 추가할 모듈을 만드는 확장 에셋입니다.</summary>
    public abstract class BootstrapModuleDefinition : ScriptableObject
    {
        public abstract IFrameworkModule CreateModule();
    }
}
