using Unity.Collections;
using Unity.Entities;

namespace WorkflowKit.Actions
{
    public enum ActionOperation { Begin, Complete, Cancel }

    public struct ActionRequestBufferElement : IBufferElementData
    {
        public Entity Actor;
        public Entity Target;
        public FixedString64Bytes Action;
        public ActionOperation Operation;
        public int Sequence;
    }

    public struct ActionStateComponent : IComponentData
    {
        public FixedString64Bytes ActiveAction;
        public int LastSequence;
    }

    public interface IActionHandler
    {
        /// <summary>현재 스코프에서 요청한 행동을 처리합니다.</summary>
        /// <param name="request">행동의 주체, 대상과 연산입니다.</param>
        /// <param name="current">요청 처리 전 행동 상태입니다.</param>
        /// <returns>상태 변경을 허용하면 참입니다.</returns>
        bool TryApply(in ActionRequestBufferElement request, in ActionStateComponent current);
    }
}
