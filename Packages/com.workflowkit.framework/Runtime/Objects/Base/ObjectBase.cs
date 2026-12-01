using System;
using Unity.Entities;
using UnityEngine;

namespace WorkflowKit.Objects
{
    public enum ObjectKind { Object, Character, MapObject }

    /// <summary>씬에 배치하거나 ECS 엔티티의 표시 객체로 연결할 공통 기반입니다.</summary>
    public class ObjectBase : MonoBehaviour
    {
        [SerializeField] private string definitionId;
        [SerializeField] private TransformUsageFlags transformUsage = TransformUsageFlags.Dynamic;
        public string DefinitionId => definitionId ?? string.Empty;
        public TransformUsageFlags TransformUsage => transformUsage;
        public Entity BoundEntity { get; private set; }
        public Unity.Entities.World BoundWorld { get; private set; }
        public virtual ObjectKind Kind => ObjectKind.Object;

        /// <summary>지정한 월드의 엔티티와 표시 객체를 연결합니다.</summary>
        /// <param name="world">엔티티가 속한 월드입니다.</param>
        /// <param name="entity">표시 객체가 바라볼 엔티티입니다.</param>
        public virtual void Initialize(Unity.Entities.World world, Entity entity)
        {
            if (world == null || !world.IsCreated || !world.EntityManager.Exists(entity))
                throw new ArgumentException("유효한 월드와 엔티티가 필요합니다.", nameof(entity));

            BoundWorld = world;
            BoundEntity = entity;
        }

        /// <summary>표시 객체가 가진 월드와 엔티티 참조를 해제합니다.</summary>
        public virtual void Release()
        {
            BoundWorld = null;
            BoundEntity = Entity.Null;
        }
    }
}
