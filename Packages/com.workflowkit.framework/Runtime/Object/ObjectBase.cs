using System;
using Unity.Entities;
using UnityEngine;
using WorkflowKit.Core;

namespace WorkflowKit.Object
{
    /// <summary>오브젝트 정의와 런타임 엔티티 연결을 제공하는 GameObject 기반입니다.</summary>
    public class ObjectBase : MonoBehaviour
    {
        [SerializeField] private string definitionId;
        [SerializeField] private TransformUsageFlags transformUsage = TransformUsageFlags.Dynamic;
        [SerializeField] private ObjectDefinition definition;
        [SerializeField] private ObjectDefinitionTable definitionTable;
        public ObjectDefinition Definition => definition;
        public ObjectDefinitionTable DefinitionTable => definitionTable;
        public string DefinitionId => definition != null ? definition.DefinitionId : definitionId ?? string.Empty;
        public TransformUsageFlags TransformUsage => transformUsage;
        public Entity BoundEntity { get; private set; }
        public Unity.Entities.World BoundWorld { get; private set; }
        public bool IsBound => BoundWorld != null && BoundWorld.IsCreated && BoundWorld.EntityManager.Exists(BoundEntity);
        internal event Action<ObjectBase> Released;

        /// <summary>지정한 월드의 엔티티와 표시 객체를 연결합니다.</summary>
        /// <param name="world">엔티티가 속한 월드입니다.</param>
        /// <param name="entity">표시 객체가 바라볼 엔티티입니다.</param>
        public virtual void Initialize(Unity.Entities.World world, Entity entity)
        {
            if (world == null || !world.IsCreated || !world.EntityManager.Exists(entity))
                throw new ArgumentException("유효한 월드와 엔티티가 필요합니다.", nameof(entity));
            if (BoundWorld != null)
                throw new InvalidOperationException("기존 엔티티 연결을 해제한 뒤 다시 초기화하세요.");

            BoundWorld = world;
            BoundEntity = entity;
            try { OnBound(); }
            catch
            {
                BoundWorld = null;
                BoundEntity = Entity.Null;
                throw;
            }
        }

        /// <summary>범위가 소유할 ECS 프리팹 인스턴스를 생성해 이 오브젝트에 연결합니다.</summary>
        public bool TryInitializeFromPrefab(ModuleRegistry scope, Entity prefab)
        {
            if (scope == null) throw new ArgumentNullException(nameof(scope));
            if (BoundWorld != null) throw new InvalidOperationException("기존 엔티티 연결을 먼저 해제하세요.");
            if (!scope.Entities.TryInstantiate(prefab, out var instance)) return false;
            try
            {
                Initialize(scope.World, instance);
                return true;
            }
            catch
            {
                if (scope.World.IsCreated && scope.World.EntityManager.Exists(instance))
                    scope.World.EntityManager.DestroyEntity(instance);
                throw;
            }
        }

        /// <summary>표시 객체가 가진 월드와 엔티티 참조를 해제합니다.</summary>
        public virtual void Release()
        {
            if (BoundWorld == null) return;
            try { OnReleased(); }
            finally
            {
                BoundWorld = null;
                BoundEntity = Entity.Null;
                Released?.Invoke(this);
            }
        }

        /// <summary>연결된 엔티티에 이미 구성된 컴포넌트를 읽습니다.</summary>
        public bool TryGetComponentData<T>(out T value) where T : unmanaged, IComponentData
        {
            value = default;
            if (!IsBound || !BoundWorld.EntityManager.HasComponent<T>(BoundEntity)) return false;
            value = BoundWorld.EntityManager.GetComponentData<T>(BoundEntity);
            return true;
        }

        /// <summary>연결된 엔티티에 이미 구성된 컴포넌트를 갱신합니다.</summary>
        public bool TrySetComponentData<T>(T value) where T : unmanaged, IComponentData
        {
            if (!IsBound || !BoundWorld.EntityManager.HasComponent<T>(BoundEntity)) return false;
            BoundWorld.EntityManager.SetComponentData(BoundEntity, value);
            return true;
        }

        /// <summary>파생 객체에서 연결 완료 후 필요한 초기화를 수행합니다.</summary>
        protected virtual void OnBound() { }

        /// <summary>파생 객체에서 연결 해제 전 필요한 정리를 수행합니다.</summary>
        protected virtual void OnReleased() { }

        /// <summary>GameObject가 파괴되면 참조와 파생 객체의 연결을 해제합니다.</summary>
        protected virtual void OnDestroy() => Release();
    }
}
