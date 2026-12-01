using Unity.Entities;

namespace WorkflowKit.Scene
{
    /// <summary>앱 공통 씬 흐름에서 사용하는 상태입니다.</summary>
    public enum GameState : byte { Boot, Logo, Title, Lobby, InGame }

    /// <summary>현재 상태가 실행 중인지, 씬 전환 중인지 나타냅니다.</summary>
    public enum GameFlowStatus : byte { Active, Loading, Failed }

    /// <summary>마지막 전환이 거절되거나 실패한 이유입니다.</summary>
    public enum GameFlowFailure : byte
    {
        None,
        InvalidTransition,
        MissingScene,
        SceneRequestRejected,
        SceneLoadFailed,
        SceneNotActive,
        ScenePreparationFailed
    }

    /// <summary>앱의 현재 상태와 진행 중인 전환을 나타내는 ECS 싱글턴 데이터입니다.</summary>
    public struct GameFlowStateComponent : IComponentData
    {
        public GameState Current;
        public GameState Target;
        public GameFlowStatus Status;
        public GameFlowFailure Failure;
        public int RequestId;
        public int Revision;
    }

    /// <summary>ECS 시스템이 새 앱 상태로 이동을 요청할 때 쓰는 버퍼 요소입니다.</summary>
    public struct GameFlowTransitionBufferElement : IBufferElementData
    {
        public GameState Target;
    }

    internal struct GameFlowEdgeBufferElement : IBufferElementData
    {
        internal GameState From;
        internal GameState To;
    }

    internal struct GameFlowLoadResultComponent : IComponentData
    {
        internal int RequestId;
        internal GameFlowFailure Failure;
    }
}
