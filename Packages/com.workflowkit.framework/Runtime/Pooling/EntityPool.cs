using System;
using System.Collections.Generic;
using Unity.Entities;

namespace WorkflowKit.Pooling
{
    public sealed class EntityPool : IDisposable
    {
        private readonly Unity.Entities.World world;
        private readonly int limit;
        private readonly Dictionary<Entity, Stack<Entity>> available = new();
        private readonly Dictionary<Entity, Entity> rented = new();
        private bool disposed;

        /// <summary>월드 한 개에서 사용할 프리팹별 풀을 만듭니다.</summary>
        /// <param name="world">대여 인스턴스가 속할 월드입니다.</param>
        /// <param name="maximumRetained">프리팹마다 비활성으로 보관할 최대 개수입니다.</param>
        public EntityPool(Unity.Entities.World world, int maximumRetained = 64)
        {
            if (world == null || !world.IsCreated) throw new ArgumentException("사용할 월드가 필요합니다.", nameof(world));
            if (maximumRetained < 0) throw new ArgumentOutOfRangeException(nameof(maximumRetained));
            this.world = world;
            limit = maximumRetained;
        }

        /// <summary>지정 프리팹의 인스턴스를 대여하고 활성화합니다.</summary>
        /// <param name="prefab">같은 월드에 등록된 Entity Prefab입니다.</param>
        /// <param name="reset">대여 시 게임별 데이터를 초기화할 함수입니다.</param>
        /// <returns>사용할 엔티티입니다.</returns>
        public Entity Rent(Entity prefab, Action<Entity> reset = null)
        {
            if (disposed || !world.IsCreated) throw new ObjectDisposedException(nameof(EntityPool));
            var manager = world.EntityManager;
            if (!manager.Exists(prefab) || !manager.HasComponent<Prefab>(prefab))
                throw new ArgumentException("같은 월드의 Entity Prefab을 지정합니다.", nameof(prefab));

            if (!available.TryGetValue(prefab, out var inactive))
            {
                inactive = new Stack<Entity>();
                available.Add(prefab, inactive);
            }

            Entity instance = Entity.Null;
            while (inactive.TryPop(out var candidate))
            {
                if (!manager.Exists(candidate)) continue;
                instance = candidate;
                break;
            }

            if (instance == Entity.Null) instance = manager.Instantiate(prefab);
            try
            {
                reset?.Invoke(instance);
                manager.SetEnabled(instance, true);
                rented.Add(instance, prefab);
                return instance;
            }
            catch
            {
                if (manager.Exists(instance)) manager.DestroyEntity(instance);
                throw;
            }
        }

        /// <summary>대여 중인 엔티티를 비활성화하고 풀에 반환합니다.</summary>
        /// <param name="instance">반납할 엔티티입니다.</param>
        /// <returns>이 풀에서 대여한 인스턴스를 반환했으면 참입니다.</returns>
        public bool Return(Entity instance)
        {
            if (disposed || !world.IsCreated || !rented.Remove(instance, out var prefab)) return false;
            var manager = world.EntityManager;
            if (!manager.Exists(instance)) return true;
            var inactive = available[prefab];
            if (!manager.Exists(prefab) || inactive.Count >= limit) manager.DestroyEntity(instance);
            else
            {
                manager.SetEnabled(instance, false);
                inactive.Push(instance);
            }

            return true;
        }

        /// <summary>풀에 소속된 모든 인스턴스의 수명을 종료합니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (world.IsCreated)
            {
                var manager = world.EntityManager;
                foreach (var id in rented.Keys)
                    if (manager.Exists(id)) manager.DestroyEntity(id);
                foreach (var stack in available.Values)
                    foreach (var id in stack)
                        if (manager.Exists(id)) manager.DestroyEntity(id);
            }

            rented.Clear();
            available.Clear();
        }
    }
}
