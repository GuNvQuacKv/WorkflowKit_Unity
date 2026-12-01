using Unity.Collections;
using Unity.Entities;

namespace WorkflowKit.World
{
    public struct WorldObjectComponent : IComponentData
    {
        public FixedString64Bytes DefinitionId;
        public WorldObjectKind Kind;
    }

    /// <summary>베이킹된 프리팹으로 지정 범위에 엔티티를 생성하는 요청입니다.</summary>
    public struct SpawnRequestBufferElement : IBufferElementData
    {
        public Entity Prefab;
        public Entity ReplyTo;

        /// <summary>생성 결과를 소유할 EntityScope.Owner입니다. 비어 있으면 WorldModule의 등록 범위를 사용합니다.</summary>
        public Entity ScopeOwner;
    }

    public struct SpawnResultComponent : IComponentData
    {
        public Entity Instance;
        public bool Succeeded;
    }

    public struct DespawnRequestBufferElement : IBufferElementData
    {
        public Entity Instance;
    }
}
