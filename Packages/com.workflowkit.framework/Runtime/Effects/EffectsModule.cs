using System;
using Unity.Collections;
using Unity.Entities;
using WorkflowKit.Core;
using Unity.Mathematics;

namespace WorkflowKit.Effects
{
    /// <summary>이펙트 요청에 사용하는 ECS 요청입니다.</summary>
    public struct EffectRequestBufferElement : IBufferElementData
    {
        public FixedString64Bytes Key;
        public Entity Target;
        public float3 Position;
        public quaternion Rotation;
        public float Duration;
    }

    public interface IEffectPlayer
    {
        /// <summary>표시 단계에서 프로젝트 구현에 요청을 적용합니다.</summary>
        /// <param name="request">실행할 명령과 대상 데이터입니다.</param>
        void Play(in EffectRequestBufferElement request);
    }

    public sealed class EffectsModule : IFrameworkModule
    {
        private readonly IEffectPlayer backend;

        /// <summary>프로젝트에서 지정한 실행 구현을 연결합니다.</summary>
        /// <param name="backend">ECS에서 발행한 요청을 실행할 구현입니다.</param>
        public EffectsModule(IEffectPlayer backend)
        {
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
        }

        /// <summary>표시 단계에서 처리할 ECS 요청 큐를 등록합니다.</summary>
        /// <param name="context">요청을 처리할 월드 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            context.AddQueue<EffectRequestBufferElement>(FrameworkPhase.Present, request => backend.Play(in request));
        }
    }
}
