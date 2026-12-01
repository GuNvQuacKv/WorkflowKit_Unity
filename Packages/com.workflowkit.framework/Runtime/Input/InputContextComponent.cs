using Unity.Collections;
using Unity.Entities;

namespace WorkflowKit.Input
{
    /// <summary>현재 월드에서 입력을 받을 상태와 활성 Override 깊이를 보관합니다.</summary>
    /// <remarks>상태 변경은 InputManager.SetState와 PushOverride로 요청합니다.</remarks>
    public struct InputContextComponent : IComponentData
    {
        /// <summary>임시 Override가 모두 끝나면 사용할 상태입니다.</summary>
        public FixedString64Bytes BaseState;

        /// <summary>이벤트를 처리할 현재 상태입니다.</summary>
        public FixedString64Bytes ActiveState;

        /// <summary>열려 있는 임시 입력 레이어 수입니다.</summary>
        public int OverrideDepth;

        /// <summary>입력을 수집한 시점과 처리하는 시점의 활성 레이어가 같은지 확인합니다.</summary>
        public uint Revision;
    }
}
