using System;
using System.Collections.Generic;
using Unity.Entities;

namespace WorkflowKit.Core
{
    /// <summary>한 월드의 모듈과 서비스 수명을 관리합니다.</summary>
    public sealed class ModuleRegistry : IDisposable
    {
        private readonly ModuleRegistry parent;
        private readonly List<ModuleRegistry> children = new();
        private readonly List<(FrameworkPhase phase, SystemHandle handle)> scheduled = new();
        private readonly List<(ComponentSystemGroup root, FrameworkSystemGroup group)> attached = new();
        private readonly Dictionary<FrameworkPhase, FrameworkSystemGroup> phaseGroups = new();
        private readonly HashSet<Type> modules = new();
        private readonly Dictionary<Type, SystemHandle> nativeSystems = new();
        private FrameworkSystemGroup fixedGroups;
        private bool settingUp = true;
        private bool running = true;
        private bool disposed;
        internal int RegisteredModules => disposed ? 0 : modules.Count;
        internal int ScheduledSystems => disposed ? 0 : scheduled.Count;
        public Unity.Entities.World World { get; }
        public ServiceScope Services { get; }

        /// <summary>현재 등록 범위의 런타임 엔티티를 생성하고 관리합니다.</summary>
        public EntityScope Entities { get; }

        /// <summary>월드의 공통 모듈을 등록하고 ECS 실행 그룹에 연결합니다.</summary>
        /// <param name="world">프레임워크 시스템을 연결할 월드입니다.</param>
        /// <param name="selected">프로젝트가 활성화할 공통 모듈 목록입니다.</param>
        public ModuleRegistry(Unity.Entities.World world, params IFrameworkModule[] selected)
            : this(world, null, selected)
        {
        }

        /// <summary>월드 공통 또는 하위 수명 범위의 모듈을 초기화합니다.</summary>
        /// <param name="world">공통 모듈과 하위 모듈이 사용할 월드입니다.</param>
        /// <param name="parent">서비스를 공유할 상위 등록기입니다.</param>
        /// <param name="selected">현재 범위에 등록할 모듈입니다.</param>
        private ModuleRegistry(Unity.Entities.World world, ModuleRegistry parent, IFrameworkModule[] selected)
        {
            if (world == null || !world.IsCreated) throw new ArgumentException("초기화된 월드가 필요합니다.", nameof(world));
            if (selected == null) throw new ArgumentNullException(nameof(selected));
            World = world;
            this.parent = parent;
            Services = new ServiceScope(parent?.Services);

            if (parent == null)
            {
                using var query = world.EntityManager.CreateEntityQuery(typeof(FrameworkOwnerComponent));
                if (!query.IsEmptyIgnoreFilter) throw new InvalidOperationException("월드에 프레임워크가 이미 등록되어 있습니다.");
            }

            Entities = new EntityScope(world);
            try
            {
                if (parent == null) world.EntityManager.AddComponent<FrameworkOwnerComponent>(Entities.Owner);
                var context = new ModuleContext(this);
                foreach (var module in selected)
                {
                    if (module == null) throw new ArgumentNullException(nameof(selected));
                    Type type = module.GetType();
                    if (parent?.ContainsModule(type) == true || !modules.Add(type))
                        throw new InvalidOperationException($"모듈이 중복 등록되었습니다. {type.FullName}");
                    module.Register(context);
                }

                foreach (var (phase, handle) in scheduled)
                    GetPhaseGroup(phase).AddSystemToUpdateList(handle);

                settingUp = false;
            }
            catch (Exception setupError)
            {
                try { Dispose(); }
                catch (Exception cleanupError) { throw new AggregateException(setupError, cleanupError); }
                throw;
            }
        }

        /// <summary>같은 월드에 수명이 분리된 모듈 범위를 등록합니다.</summary>
        /// <param name="selected">하위 범위가 직접 소유할 모듈입니다. 상위 서비스는 함께 조회할 수 있습니다.</param>
        /// <returns>전환 시 해제할 하위 등록기입니다. 유니티 메인 스레드에서 ECS 시스템 업데이트 바깥에 호출합니다.</returns>
        public ModuleRegistry CreateScope(params IFrameworkModule[] selected)
        {
            if (disposed) throw new ObjectDisposedException(nameof(ModuleRegistry));
            if (settingUp) throw new InvalidOperationException("상위 모듈의 초기화가 끝난 후 범위를 생성합니다.");
            var scope = new ModuleRegistry(World, this, selected);
            children.Add(scope);
            return scope;
        }

        /// <summary>현재 범위나 상위 범위가 해당 모듈을 제공하는지 조회합니다.</summary>
        /// <typeparam name="T">조회할 모듈 타입입니다.</typeparam>
        /// <returns>조회 가능한 모듈이면 참입니다.</returns>
        public bool IsEnabled<T>() where T : IFrameworkModule => ContainsModule(typeof(T));

        /// <summary>지정한 모듈을 현재 범위와 상위 범위에서 검색합니다.</summary>
        /// <param name="type">조회할 모듈 타입입니다.</param>
        /// <returns>모듈이 등록되어 있으면 참입니다.</returns>
        private bool ContainsModule(Type type)
        {
            return !disposed && (modules.Contains(type) || parent?.ContainsModule(type) == true);
        }

        /// <summary>소유한 시스템 그룹의 실행을 일시 중지하거나 재개합니다.</summary>
        /// <param name="enabled">그룹을 실행할지 지정합니다.</param>
        public void SetRunning(bool enabled)
        {
            if (disposed || !World.IsCreated) return;
            running = enabled;
            foreach (var (_, group) in attached)
                group.Enabled = enabled;
        }

        /// <summary>불관리 시스템을 생성하고 지정한 단계에 예약합니다.</summary>
        /// <typeparam name="T">생성할 시스템 타입입니다.</typeparam>
        /// <param name="phase">실행 위치입니다.</param>
        internal void AddSystem<T>(FrameworkPhase phase) where T : unmanaged, ISystem
        {
            ValidatePhase(phase);
            Type type = typeof(T);
            var existing = World.GetExistingSystem<T>();
            var root = this;
            while (root.parent != null) root = root.parent;

            if (HasNativeSystemInBranch(type) || root.HasRunningNativeSystem(type) ||
                (existing != SystemHandle.Null && !root.OwnsSuspendedSystem(type, existing)))
                throw new InvalidOperationException($"시스템이 이미 월드에 등록되었습니다. {type.FullName}");

            var handle = World.CreateSystem<T>();
            nativeSystems.Add(type, handle);
            scheduled.Add((phase, handle));
        }

        /// <summary>현재 범위 또는 상위 범위가 같은 시스템을 소유하는지 확인합니다.</summary>
        /// <param name="type">확인할 시스템 타입입니다.</param>
        /// <returns>현재 등록 계층에 있으면 참입니다.</returns>
        private bool HasNativeSystemInBranch(Type type) =>
            nativeSystems.ContainsKey(type) || parent?.HasNativeSystemInBranch(type) == true;

        /// <summary>현재 월드에서 실행 중인 프레임워크 범위의 시스템을 찾습니다.</summary>
        /// <param name="type">확인할 시스템 타입입니다.</param>
        /// <returns>실행 중인 범위에 같은 타입이 있으면 참입니다.</returns>
        private bool HasRunningNativeSystem(Type type)
        {
            if (running && nativeSystems.ContainsKey(type)) return true;
            foreach (var scope in children)
                if (scope.HasRunningNativeSystem(type)) return true;
            return false;
        }

        /// <summary>월드가 반환한 기존 시스템이 일시 중지된 씬 범위의 소유인지 확인합니다.</summary>
        /// <param name="type">기존 시스템 타입입니다.</param>
        /// <param name="handle">월드에서 조회한 시스템 핸들입니다.</param>
        /// <returns>보존된 범위가 기존 시스템을 소유하면 참입니다.</returns>
        private bool OwnsSuspendedSystem(Type type, SystemHandle handle)
        {
            if (!running && nativeSystems.TryGetValue(type, out var owned) && owned == handle) return true;
            foreach (var scope in children)
                if (scope.OwnsSuspendedSystem(type, handle)) return true;
            return false;
        }

        /// <summary>유니티 API를 연결하는 작업을 지정한 단계에 예약합니다.</summary>
        /// <param name="phase">실행 위치입니다.</param>
        /// <param name="tick">실행할 작업입니다.</param>
        internal void AddTick(FrameworkPhase phase, Action tick)
        {
            ValidatePhase(phase);
            if (tick == null) throw new ArgumentNullException(nameof(tick));
            var system = World.CreateSystemManaged<FrameworkAdapterSystem>();
            system.Tick = tick;
            scheduled.Add((phase, system.SystemHandle));
        }

        /// <summary>등록 시점과 실행 단계의 유효성을 검사합니다.</summary>
        /// <param name="phase">등록할 실행 단계입니다.</param>
        private void ValidatePhase(FrameworkPhase phase)
        {
            if (!settingUp || disposed) throw new InvalidOperationException("모듈 초기화 중에 시스템을 등록합니다.");
            if (phase < FrameworkPhase.Receive || phase > FrameworkPhase.Present)
                throw new ArgumentOutOfRangeException(nameof(phase));
        }

        /// <summary>공통 단계 순서를 따르는 현재 범위의 실행 그룹을 가져옵니다.</summary>
        /// <param name="phase">조회하거나 생성할 실행 단계입니다.</param>
        /// <returns>시스템을 연결할 실행 그룹입니다.</returns>
        private FrameworkSystemGroup GetPhaseGroup(FrameworkPhase phase)
        {
            if (phaseGroups.TryGetValue(phase, out var group)) return group;

            if (parent != null)
            {
                group = AttachGroup(parent.GetPhaseGroup(phase));
            }
            else if (phase == FrameworkPhase.Receive)
            {
                group = AttachGroup(World.GetOrCreateSystemManaged<InitializationSystemGroup>());
            }
            else if (phase == FrameworkPhase.Present)
            {
                group = AttachGroup(World.GetOrCreateSystemManaged<PresentationSystemGroup>());
            }
            else
            {
                if (fixedGroups == null)
                {
                    fixedGroups = AttachGroup(World.GetOrCreateSystemManaged<FixedStepSimulationSystemGroup>());
                    phaseGroups.Add(FrameworkPhase.Plan, AttachGroup(fixedGroups));
                    phaseGroups.Add(FrameworkPhase.Move, AttachGroup(fixedGroups));
                    phaseGroups.Add(FrameworkPhase.Resolve, AttachGroup(fixedGroups));
                }
                return phaseGroups[phase];
            }

            phaseGroups.Add(phase, group);
            return group;
        }

        /// <summary>상위 ECS 그룹에 등록기가 소유하는 실행 그룹을 연결합니다.</summary>
        /// <param name="root">실행 그룹을 연결할 상위 그룹입니다.</param>
        /// <returns>등록기가 해제할 새 그룹입니다.</returns>
        private FrameworkSystemGroup AttachGroup(ComponentSystemGroup root)
        {
            var group = World.CreateSystemManaged<FrameworkSystemGroup>();
            group.Enabled = running;
            attached.Add((root, group));
            root.AddSystemToUpdateList(group);
            return group;
        }

        /// <summary>하위 범위와 시스템, 소유 서비스, 런타임 엔티티를 해제합니다.</summary>
        public void Dispose() => Dispose(false);

        /// <summary>Unity가 시스템과 엔티티를 정리하는 동안 소유 서비스만 종료합니다.</summary>
        internal void DisposeForWorldShutdown() => Dispose(true);

        /// <summary>하위 범위와 소유 자원을 정리합니다.</summary>
        /// <param name="worldShutdown">월드가 시스템과 엔티티를 직접 종료 중인지 나타냅니다.</param>
        private void Dispose(bool worldShutdown)
        {
            if (disposed) return;
            disposed = true;
            var failures = new List<Exception>();
            for (int i = children.Count - 1; i >= 0; i--)
            {
                try { children[i].Dispose(worldShutdown); }
                catch (Exception error) { failures.Add(error); }
            }
            children.Clear();
            parent?.children.Remove(this);

            if (!worldShutdown && World.IsCreated)
            {
                for (int i = attached.Count - 1; i >= 0; i--)
                {
                    var (root, group) = attached[i];
                    try
                    {
                        root.RemoveSystemFromUpdateList(group);
                        root.SortSystems();
                        World.DestroySystemManaged(group);
                    }
                    catch (Exception error) { failures.Add(error); }
                }

                for (int i = scheduled.Count - 1; i >= 0; i--)
                {
                    try { World.DestroySystem(scheduled[i].handle); }
                    catch (Exception error) { failures.Add(error); }
                }
            }

            try { Services.Dispose(); }
            catch (Exception error) { failures.Add(error); }
            if (!worldShutdown)
            {
                try { Entities.Dispose(); }
                catch (Exception error) { failures.Add(error); }
            }
            attached.Clear();
            scheduled.Clear();
            nativeSystems.Clear();
            phaseGroups.Clear();
            if (failures.Count != 0) throw new AggregateException(failures);
        }
    }
}
