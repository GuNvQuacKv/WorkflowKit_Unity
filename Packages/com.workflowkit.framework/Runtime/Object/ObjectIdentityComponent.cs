using Unity.Collections;
using Unity.Entities;

namespace WorkflowKit.Object
{
    /// <summary>베이킹된 엔티티가 어떤 공통 오브젝트 정의를 사용하는지 나타냅니다.</summary>
    public struct ObjectIdentityComponent : IComponentData
    {
        public FixedString64Bytes DefinitionId;
    }
}
