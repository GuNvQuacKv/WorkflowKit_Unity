using System;
using WorkflowKit.Core;

namespace WorkflowKit.UI
{
    public sealed class UIModule : IFrameworkModule
    {
        private readonly IUIBackend backend;

        /// <summary>요청이 들어올 때 리소스 풀에서 화면을 가져오는 모듈을 만듭니다.</summary>
        public UIModule() { }

        /// <summary>프로젝트의 기존 화면 표시기를 연결합니다.</summary>
        /// <param name="backend">열기, 닫기, 갱신을 직접 실행하는 화면 구현입니다.</param>
        public UIModule(IUIBackend backend)
        {
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
        }

        /// <summary>월드에 화면 관리자와 ECS 표시 요청 큐를 등록합니다.</summary>
        /// <param name="context">표시 시스템과 ECS 화면 데이터가 속할 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            var lifecycle = backend == null ? new UIViewLifecycle(context) : null;
            var manager = lifecycle != null ? new UIManager(lifecycle) : new UIManager(backend);
            context.Services.Register(manager, true);
            context.AddQueue<UIRequestBufferElement>(FrameworkPhase.Present, manager.Apply);
            if (lifecycle != null) context.AddTick(FrameworkPhase.Present, lifecycle.Tick);
        }
    }
}
