using Unity.Entities;

namespace WorkflowKit.Core
{
    /// <summary>활성 상태이면 해당 월드에서 새 게임 입력의 처리를 잠시 차단합니다.</summary>
    public struct InputMaskComponent : IComponentData, IEnableableComponent { }
}
