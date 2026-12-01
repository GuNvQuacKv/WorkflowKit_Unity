using Unity.Collections;
using Unity.Entities;

namespace WorkflowKit.Objects
{
    [BakeDerivedTypes]
    public sealed class ObjectBaseBaker : Baker<ObjectBase>
    {
        /// <summary>프리팹의 정의 식별자와 분류를 엔티티에 기록합니다.</summary>
        /// <param name="authoring">베이킹할 GameObject 기반 오브젝트입니다.</param>
        public override void Bake(ObjectBase authoring)
        {
            var entity = GetEntity(authoring.TransformUsage);
            AddComponent(entity, new ObjectComponent
            {
                DefinitionId = new FixedString64Bytes(authoring.DefinitionId),
                Kind = authoring.Kind
            });
        }
    }
}
