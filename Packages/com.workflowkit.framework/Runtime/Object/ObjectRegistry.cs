using System;
using System.Collections.Generic;
using Unity.Entities;
using WorkflowKit.Core;

namespace WorkflowKit.Object
{
    /// <summary>프로젝트가 정한 인스턴스 ID로 연결된 오브젝트를 관리합니다. 엔티티를 소유하지 않습니다.</summary>
    public sealed class ObjectRegistry : IDisposable
    {
        private readonly Dictionary<string, ObjectBase> byId = new(StringComparer.Ordinal);
        private readonly Dictionary<ObjectBase, Registration> byObject = new();
        private readonly Dictionary<(Unity.Entities.World world, Entity entity), ObjectBase> byEntity = new();
        private bool disposed;

        private readonly struct Registration
        {
            public readonly string Id;
            public readonly Unity.Entities.World World;
            public readonly Entity Entity;
            public Registration(string id, Unity.Entities.World world, Entity entity)
            {
                Id = id;
                World = world;
                Entity = entity;
            }
        }

        /// <summary>살아 있는 연결을 등록합니다. ID는 저장 및 복원 시 유지되는 프로젝트 식별자입니다.</summary>
        public void Register(string instanceId, ObjectBase instance)
        {
            ThrowIfDisposed();
            if (string.IsNullOrWhiteSpace(instanceId)) throw new ArgumentException("오브젝트 인스턴스 ID가 필요합니다.", nameof(instanceId));
            if (instance == null || !instance.IsBound) throw new ArgumentException("연결된 오브젝트가 필요합니다.", nameof(instance));
            if (byId.TryGetValue(instanceId, out var old) && (old == null || !old.IsBound)) Remove(instanceId, old);
            if (byId.ContainsKey(instanceId) || byObject.ContainsKey(instance))
                throw new InvalidOperationException($"이미 등록된 오브젝트 또는 ID입니다: {instanceId}");
            var key = (world: instance.BoundWorld, entity: instance.BoundEntity);
            if (byEntity.TryGetValue(key, out var existing))
            {
                if (existing != null && existing.IsBound)
                    throw new InvalidOperationException("같은 엔티티를 여러 오브젝트로 등록할 수 없습니다.");
                if (!ReferenceEquals(existing, null) && byObject.TryGetValue(existing, out var stale)) Remove(stale.Id, existing);
                else byEntity.Remove(key);
            }
            byId.Add(instanceId, instance);
            byObject.Add(instance, new Registration(instanceId, key.world, key.entity));
            byEntity.Add(key, instance);
            instance.Released += OnReleased;
        }

        /// <summary>살아 있는 오브젝트를 ID로 찾습니다. 해제된 연결은 등록에서 제거합니다.</summary>
        public bool TryGet(string instanceId, out ObjectBase instance)
        {
            ThrowIfDisposed();
            instance = null;
            if (string.IsNullOrWhiteSpace(instanceId) || !byId.TryGetValue(instanceId, out var found)) return false;
            if (found == null || !found.IsBound)
            {
                Remove(instanceId, found);
                return false;
            }
            instance = found;
            return true;
        }

        /// <summary>등록만 해제합니다. GameObject와 엔티티는 파괴하지 않습니다.</summary>
        public bool Unregister(string instanceId)
        {
            ThrowIfDisposed();
            if (string.IsNullOrWhiteSpace(instanceId) || !byId.TryGetValue(instanceId, out var instance)) return false;
            Remove(instanceId, instance);
            return true;
        }

        /// <summary>유효한 등록을 ID 순서로 복사합니다.</summary>
        public IReadOnlyList<KeyValuePair<string, ObjectBase>> GetRegistered()
        {
            ThrowIfDisposed();
            var keys = new List<string>(byId.Keys);
            keys.Sort(StringComparer.Ordinal);
            var result = new List<KeyValuePair<string, ObjectBase>>(keys.Count);
            foreach (var key in keys)
                if (TryGet(key, out var instance)) result.Add(new KeyValuePair<string, ObjectBase>(key, instance));
            return result.AsReadOnly();
        }

        private void OnReleased(ObjectBase instance)
        {
            if (byObject.TryGetValue(instance, out var registration)) Remove(registration.Id, instance);
        }

        private void Remove(string id, ObjectBase instance)
        {
            byId.Remove(id);
            if (ReferenceEquals(instance, null)) return;
            if (byObject.TryGetValue(instance, out var registration))
            {
                byObject.Remove(instance);
                byEntity.Remove((registration.World, registration.Entity));
            }
            instance.Released -= OnReleased;
        }

        private void ThrowIfDisposed()
        {
            if (disposed) throw new ObjectDisposedException(nameof(ObjectRegistry));
        }

        public void Dispose()
        {
            if (disposed) return;
            foreach (var instance in byObject.Keys)
                if (!ReferenceEquals(instance, null)) instance.Released -= OnReleased;
            byId.Clear();
            byObject.Clear();
            byEntity.Clear();
            disposed = true;
        }
    }

    /// <summary>오브젝트 등록기를 현재 모듈 범위에 연결합니다.</summary>
    public sealed class ObjectRegistryModule : IFrameworkModule
    {
        public void Register(ModuleContext context) => context.Services.Register(new ObjectRegistry(), true);
    }
}
