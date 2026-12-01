using Unity.Collections;
using Unity.Entities;
using Unity.Entities.Serialization;

namespace WorkflowKit.Scene
{
    /// <summary>씬 인스턴스 전체의 데이터 준비 및 실행 상태입니다.</summary>
    public enum SceneEntityStatus : byte { Preparing, Active, Suspended, Failed }

    /// <summary>앱 World 안에서 Unity 씬 인스턴스마다 한 개씩 존재하는 구분 데이터입니다.</summary>
    public struct SceneEntityComponent : IComponentData
    {
        public FixedString512Bytes Path;
        public int UnitySceneHandle;
        public SceneLifetime Lifetime;
        public SceneEntityStatus Status;
        public Entity ScopeOwner;
    }

    /// <summary>씬 인스턴스가 소유하고 로드할 SubScene 한 건입니다.</summary>
    public struct SceneSubSceneBufferElement : IBufferElementData
    {
        public EntitySceneReference Reference;
        public Entity SceneEntity;
    }

    /// <summary>씬 매니저가 제어하는 현재 활성 ECS 씬 엔티티를 기록합니다.</summary>
    public struct SceneManagerComponent : IComponentData
    {
        public Entity ActiveScene;
        public ScenePreparationStatus ActivePreparation;
    }

    /// <summary>Override와 복귀할 씬의 Unity 인스턴스 핸들입니다.</summary>
    public struct SceneOverrideBufferElement : IBufferElementData
    {
        public int SceneHandle;
        public int UnderlyingHandle;
    }
}
