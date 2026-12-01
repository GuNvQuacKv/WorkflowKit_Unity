using Unity.Entities;
using System;
using WorkflowKit.Core;
using WorkflowKit.Scene;
using WorkflowKit.UI;

namespace WorkflowKit.Bootstrap
{
    /// <summary>씬 매니저와 UI 매니저를 등록한 뒤 공통 게임 FSM을 시작하는 프로젝트 기반입니다.</summary>
    public abstract partial class BaseGameEntitySystem : BaseSceneSystem
    {
        /// <summary>프로젝트가 앱 공용으로 사용할 UI 모듈을 만듭니다.</summary>
        /// <returns>필요 시 표시하는 UI 관리자 또는 프로젝트 백엔드가 연결된 모듈입니다.</returns>
        protected virtual UIModule CreateUIModule() => new UIModule();

        /// <summary>씬과 UI 매니저 외에 프로젝트가 앱 수명으로 유지할 모듈을 만듭니다.</summary>
        /// <returns>UI 초기화 후 FSM 앞에 등록할 모듈입니다.</returns>
        protected virtual IFrameworkModule[] CreateSharedModules() => Array.Empty<IFrameworkModule>();

        /// <summary>공통 FSM의 상태에 프로젝트 씬과 처리기를 연결합니다.</summary>
        /// <returns>상태별 씬 정보와 선택적 처리기입니다.</returns>
        protected abstract GameStateBinding[] CreateStateBindings();

        /// <summary>UI와 공용 모듈을 등록하고 마지막에 FSM을 활성화합니다.</summary>
        /// <returns>기본 씬 모듈 다음에 초기화할 앱 모듈입니다.</returns>
        protected sealed override IFrameworkModule[] CreateAppModules()
        {
            var sharedModules = CreateSharedModules() ?? throw new InvalidOperationException("Bootstrap 공통 모듈 목록을 확인해 주세요.");
            var modules = new IFrameworkModule[sharedModules.Length + 2];
            modules[0] = CreateUIModule();
            Array.Copy(sharedModules, 0, modules, 1, sharedModules.Length);
            modules[modules.Length - 1] = new GameFlowModule(CreateStateBindings());
            return modules;
        }
    }
}
