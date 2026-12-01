using System;
using Unity.Entities;
using UnityEngine;

namespace WorkflowKit.Object
{
    /// <summary>오브젝트 정의에 결합할 ECS 기능의 설정 기반입니다.</summary>
    public abstract class ObjectFeatureDefinition : ScriptableObject
    {
        public abstract Type ComponentType { get; }
        public virtual TransformUsageFlags RequiredTransformUsage => TransformUsageFlags.None;
        public abstract void Bake(IBaker baker, Entity entity);
    }

    /// <summary>한 ECS 컴포넌트를 초기화하는 기능 설정입니다.</summary>
    public abstract class ObjectFeatureDefinition<T> : ObjectFeatureDefinition where T : unmanaged, IComponentData
    {
        public sealed override Type ComponentType => typeof(T);
        public sealed override void Bake(IBaker baker, Entity entity) => baker.AddComponent(entity, CreateInitialData());
        protected abstract T CreateInitialData();
    }
}
