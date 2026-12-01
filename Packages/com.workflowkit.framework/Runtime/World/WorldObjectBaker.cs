using Unity.Collections;
using Unity.Entities;

namespace WorkflowKit.World
{
    [BakeDerivedTypes]
    public sealed class WorldObjectBaker : Baker<WorldObject>
    {
        /// <summary>프리팹의 정의 식별자와 분류를 엔티티에 기록합니다.</summary>
        /// <param name="authoring">베이킹할 월드 오브젝트입니다.</param>
        public override void Bake(WorldObject authoring)
        {
            var entity = GetEntity(authoring.TransformUsage);
            AddComponent(entity, new WorldObjectComponent
            {
                DefinitionId = new FixedString64Bytes(authoring.DefinitionId),
                Kind = authoring.Kind
            });
        }
    }
}
