using System;
using Unity.Collections;
using Unity.Entities;
using WorkflowKit.Core;

namespace WorkflowKit.Camera
{
    /// <summary>카메라 명령에 사용하는 ECS 요청입니다.</summary>
    public struct CameraRequestBufferElement : IBufferElementData
    {
        public Entity Target;
        public FixedString64Bytes Shot;
        public float BlendSeconds;
        public float Zoom;
    }

    public interface ICameraPresenter
    {
        /// <summary>표시 단계에서 프로젝트 구현에 요청을 적용합니다.</summary>
        /// <param name="request">실행할 명령과 대상 데이터입니다.</param>
        void Apply(in CameraRequestBufferElement request);
    }

    public sealed class CameraModule : IFrameworkModule
    {
        private readonly ICameraPresenter backend;

        /// <summary>프로젝트에서 지정한 실행 구현을 연결합니다.</summary>
        /// <param name="backend">ECS에서 발행한 요청을 실행할 구현입니다.</param>
        public CameraModule(ICameraPresenter backend)
        {
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
        }

        /// <summary>표시 단계에서 처리할 ECS 요청 큐를 등록합니다.</summary>
        /// <param name="context">요청을 처리할 월드 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            context.AddQueue<CameraRequestBufferElement>(FrameworkPhase.Present, request => backend.Apply(in request));
        }
    }
}
