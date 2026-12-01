using System;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace WorkflowKit.Input
{
    /// <summary>키나 액션 이벤트의 시작, 실행, 취소 시점을 표시합니다.</summary>
    [Flags]
    public enum InputEventPhase : byte
    {
        Started = 1,
        Performed = 2,
        Canceled = 4,
        All = Started | Performed | Canceled
    }

    /// <summary>장치 콜백에서 복사해 ECS 수신 단계까지 전달하는 입력입니다.</summary>
    public struct InputActionEventBufferElement : IBufferElementData
    {
        /// <summary>프로젝트에서 키나 액션에 지정한 이름입니다.</summary>
        public FixedString64Bytes Action;

        /// <summary>같은 월드의 대상 엔티티입니다. 앱 공용 입력에는 Entity.Null을 사용합니다.</summary>
        public Entity Target;

        /// <summary>이 샘플에 해당하는 한 가지 입력 단계입니다.</summary>
        public InputEventPhase Phase;

        /// <summary>버튼, 축 또는 벡터 값을 담습니다. 각 성분의 의미는 연결 시 지정합니다.</summary>
        public float4 Value;

        /// <summary>입력 소스가 제공한 초 단위 이벤트 시각입니다.</summary>
        public double TimeSeconds;

        /// <summary>입력 장치의 식별 값입니다. 장치를 지정하지 않으면 0입니다.</summary>
        public int DeviceId;

        internal uint ContextRevision;
    }
}
