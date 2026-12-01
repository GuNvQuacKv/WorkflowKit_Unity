using Unity.Collections;
using Unity.Entities;
using UnityEngine.SceneManagement;

namespace WorkflowKit.Scene
{
    public enum SceneRequestOperation : byte { Load, CloseOverride }

    public struct SceneRequestBufferElement : IBufferElementData
    {
        public Entity ReplyTo;
        public int RequestId;
        public FixedString128Bytes Scene;
        public LoadSceneMode Mode;
        public SceneLifetime Lifetime;
        public SceneRequestOperation Operation;
    }

    public enum SceneLoadStatus { Rejected, Loading, Complete, Failed }

    public struct SceneLoadStateComponent : IComponentData
    {
        public int RequestId;
        public SceneLoadStatus Status;
        public float Progress;
    }
}
