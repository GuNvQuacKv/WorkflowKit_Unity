using Unity.Collections;
using Unity.Entities;

namespace WorkflowKit.Objects
{
    /// <summary>베이킹된 오브젝트의 공통 식별 정보입니다.</summary>
    public struct ObjectComponent : IComponentData
    {
        public FixedString64Bytes DefinitionId;
        public ObjectKind Kind;
    }
}
