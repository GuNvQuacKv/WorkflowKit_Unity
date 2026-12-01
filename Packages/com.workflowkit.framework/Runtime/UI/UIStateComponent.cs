using Unity.Collections;
using Unity.Entities;

namespace WorkflowKit.UI
{
    public enum UIState { Loading, PreOpen, Opening, Open, Closing }

    /// <summary>현재 대여 중인 화면의 표시 단계와 데이터 엔티티를 ECS에서 조회할 수 있게 합니다.</summary>
    public struct UIStateComponent : IComponentData
    {
        public FixedString64Bytes View;
        public Entity DataSource;
        public UIState State;
    }
}
