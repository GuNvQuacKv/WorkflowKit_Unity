using System;
using Unity.Collections;
using Unity.Entities;

namespace WorkflowKit.Core
{
    /// <summary>등록 범위가 런타임에 만든 엔티티의 수명을 관리합니다.</summary>
    public sealed class EntityScope
    {
        private readonly Unity.Entities.World world;
        private bool disposed;

        /// <summary>같은 월드에서 스폰 요청의 소유 범위를 지정할 식별자입니다.</summary>
        public Entity Owner { get; }

        /// <summary>엔티티 등록 범위를 만듭니다.</summary>
        /// <param name="world">엔티티를 생성할 월드입니다.</param>
        internal EntityScope(Unity.Entities.World world)
        {
            this.world = world;
            Owner = world.EntityManager.CreateEntity(typeof(EntityScopeOwnerComponent));
        }

        /// <summary>현재 범위에 속하는 엔티티를 메인 스레드에서 생성합니다.</summary>
        /// <param name="components">생성 시 붙일 컴포넌트 타입입니다.</param>
        /// <returns>현재 범위를 해제할 때 함께 제거할 엔티티입니다.</returns>
        public Entity Create(params ComponentType[] components)
        {
            if (components == null) throw new ArgumentNullException(nameof(components));
            var manager = GetManager();
            return SetOwner(manager, manager.CreateEntity(components), Owner);
        }

        /// <summary>유효한 범위에 프리팹을 메인 스레드에서 인스턴스화합니다.</summary>
        /// <param name="prefab">같은 월드의 Entity Prefab입니다.</param>
        /// <param name="instance">생성한 인스턴스입니다. 실패하면 Entity.Null입니다.</param>
        /// <param name="scopeOwner">대상 범위의 식별자입니다. 비어 있으면 현재 범위를 사용합니다.</param>
        /// <returns>프리팹과 대상 범위가 살아 있고 인스턴스를 만들었으면 참입니다.</returns>
        /// <remarks>씬 전환 이후에도 사용할 인스턴스에는 앱 수명의 프리팹 데이터를 사용합니다.</remarks>
        public bool TryInstantiate(Entity prefab, out Entity instance, Entity scopeOwner = default)
        {
            var manager = GetManager();
            if (scopeOwner == Entity.Null) scopeOwner = Owner;
            if (!manager.HasComponent<EntityScopeOwnerComponent>(scopeOwner) || !manager.HasComponent<Prefab>(prefab))
            {
                instance = Entity.Null;
                return false;
            }

            instance = SetOwner(manager, manager.Instantiate(prefab), scopeOwner);
            return true;
        }

        /// <summary>현재 범위에서 만들 수 있는 활성 월드의 매니저를 조회합니다.</summary>
        /// <returns>범위가 속한 월드의 엔티티 매니저입니다.</returns>
        private EntityManager GetManager()
        {
            if (disposed || !world.IsCreated) throw new ObjectDisposedException(nameof(EntityScope));
            var manager = world.EntityManager;
            if (!manager.HasComponent<EntityScopeOwnerComponent>(Owner)) throw new ObjectDisposedException(nameof(EntityScope));
            return manager;
        }

        /// <summary>생성한 엔티티를 지정 범위에 등록합니다.</summary>
        /// <param name="manager">등록할 엔티티가 속한 월드의 매니저입니다.</param>
        /// <param name="entity">생성한 엔티티 또는 프리팹 인스턴스의 루트입니다.</param>
        /// <param name="owner">엔티티를 소유하는 범위의 식별자입니다.</param>
        /// <returns>소유 범위를 기록한 엔티티입니다.</returns>
        private static Entity SetOwner(EntityManager manager, Entity entity, Entity owner)
        {
            try
            {
                manager.AddSharedComponent(entity, new EntityScopeMemberComponent { Owner = owner });
                return entity;
            }
            catch
            {
                manager.DestroyEntity(entity);
                throw;
            }
        }

        /// <summary>이 범위가 만든 비활성 엔티티와 연결된 프리팹 자식까지 함께 제거합니다.</summary>
        internal void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (!world.IsCreated) return;

            var manager = world.EntityManager;
            try
            {
                using var query = manager.CreateEntityQuery(new EntityQueryDesc
                {
                    All = new[] { ComponentType.ReadOnly<EntityScopeMemberComponent>() },
                    Options = EntityQueryOptions.IncludeDisabledEntities | EntityQueryOptions.IncludePrefab
                });
                query.SetSharedComponentFilter(new EntityScopeMemberComponent { Owner = Owner });
                using var owned = query.ToEntityArray(Allocator.Temp);
                manager.DestroyEntity(owned);
            }
            finally
            {
                if (manager.Exists(Owner)) manager.DestroyEntity(Owner);
            }
        }
    }

    internal struct EntityScopeOwnerComponent : IComponentData { }

    internal struct EntityScopeMemberComponent : ISharedComponentData
    {
        public Entity Owner;
    }
}
