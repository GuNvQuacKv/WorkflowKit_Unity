using System;
using Unity.Entities;

namespace WorkflowKit.Core
{
    [DisableAutoCreation]
    internal sealed partial class FrameworkSystemGroup : ComponentSystemGroup
    {
        /// <summary>등록기가 배치한 단계 순서를 사용합니다.</summary>
        protected override void OnCreate()
        {
            base.OnCreate();
            EnableSystemSorting = false;
        }
    }

    [DisableAutoCreation]
    internal sealed partial class FrameworkAdapterSystem : SystemBase
    {
        internal Action Tick { get; set; }

        /// <summary>이 프레임에 등록된 어댑터를 실행합니다.</summary>
        protected override void OnUpdate() => Tick();
    }

    internal struct FrameworkOwnerComponent : IComponentData { }
}
