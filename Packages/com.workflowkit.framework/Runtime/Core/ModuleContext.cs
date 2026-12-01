using System;
using Unity.Entities;

namespace WorkflowKit.Core
{
    /// <summary>특정 월드에서 모듈의 시스템과 서비스를 연결합니다.</summary>
    public sealed class ModuleContext
    {
        private readonly ModuleRegistry registry;
        public int RegisteredModules => registry.RegisteredModules;
        public int ScheduledSystems => registry.ScheduledSystems;
        public Unity.Entities.World World => registry.World;
        public ServiceScope Services => registry.Services;

        /// <summary>모듈이 등록된 범위의 런타임 엔티티를 관리합니다.</summary>
        public EntityScope Entities => registry.Entities;

        /// <summary>프레임워크 등록 문맥을 생성합니다.</summary>
        /// <param name="registry">문맥을 소유한 모듈 등록기입니다.</param>
        internal ModuleContext(ModuleRegistry registry)
        {
            this.registry = registry;
        }

        /// <summary>단계에 따라 불관리 ECS 시스템을 등록합니다.</summary>
        /// <typeparam name="T">등록할 ECS 시스템 타입입니다.</typeparam>
        /// <param name="phase">시스템을 실행할 단계입니다.</param>
        public void AddSystem<T>(FrameworkPhase phase) where T : unmanaged, ISystem
        {
            registry.AddSystem<T>(phase);
        }

        /// <summary>메인 스레드에서 실행할 서비스 작업을 등록합니다.</summary>
        /// <param name="phase">작업을 실행할 단계입니다.</param>
        /// <param name="tick">시스템이 실행할 작업입니다.</param>
        public void AddTick(FrameworkPhase phase, Action tick)
        {
            registry.AddTick(phase, tick);
        }

        /// <summary>ECS 버퍼를 만들고 등록된 단계에서 요청을 소비하도록 연결합니다.</summary>
        /// <typeparam name="T">요청을 나타내는 버퍼 요소 타입입니다.</typeparam>
        /// <param name="phase">요청을 처리할 단계입니다.</param>
        /// <param name="handler">요청 한 건을 처리하는 함수입니다.</param>
        /// <param name="capacity">한 번에 대기할 수 있는 최대 요청 수입니다.</param>
        /// <returns>등록된 ECS 요청 큐입니다.</returns>
        public EcsQueue<T> AddQueue<T>(FrameworkPhase phase, Action<T> handler, int capacity = 1024)
            where T : unmanaged, IBufferElementData
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            var queue = new EcsQueue<T>(World, capacity);
            try { Services.Register(queue, true); }
            catch { queue.Dispose(); throw; }

            AddTick(phase, () => queue.Drain(handler));
            return queue;
        }
    }
}
