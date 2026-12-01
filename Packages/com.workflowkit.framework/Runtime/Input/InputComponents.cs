using Unity.Entities;
using Unity.Mathematics;

namespace WorkflowKit.Input
{
    public struct InputStateComponent : IComponentData
    {
        public float2 Move;
        public uint Pressed;
        public uint Held;
        public uint Sequence;
    }

    public interface IInputSource
    {
        /// <summary>대상별 입력 샘플을 하나 가져옵니다.</summary>
        /// <param name="target">입력을 사용할 엔티티입니다.</param>
        /// <param name="input">방향과 버튼으로 구성된 입력 샘플입니다.</param>
        /// <returns>샘플을 읽었으면 참입니다.</returns>
        bool TryRead(out Entity target, out InputStateComponent input);
    }
}
