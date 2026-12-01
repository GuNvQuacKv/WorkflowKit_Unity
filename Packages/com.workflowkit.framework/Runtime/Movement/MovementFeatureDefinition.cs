using Unity.Mathematics;
using Unity.Entities;
using UnityEngine;
using WorkflowKit.Object;

namespace WorkflowKit.Movement
{
    /// <summary>이동 의도 데이터의 초기값을 지정합니다.</summary>
    [CreateAssetMenu(menuName = "WorkflowKit/Object/Features/Movement", fileName = "MovementFeature")]
    public sealed class MovementFeatureDefinition : ObjectFeatureDefinition<MovementIntentComponent>
    {
        [SerializeField] private Vector3 initialVelocity;
        public override TransformUsageFlags RequiredTransformUsage => TransformUsageFlags.Dynamic;

        protected override MovementIntentComponent CreateInitialData() => new MovementIntentComponent
        {
            Velocity = new float3(initialVelocity.x, initialVelocity.y, initialVelocity.z)
        };
    }
}
