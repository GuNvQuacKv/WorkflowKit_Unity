using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace WorkflowKit.UI
{
    /// <summary>뷰가 데이터를 읽고 자신의 ECS 상태를 확인하는 데 필요한 열기 문맥입니다.</summary>
    public readonly struct UIOpenContext
    {
        public Unity.Entities.World World { get; }
        public FixedString64Bytes View { get; }
        public Entity ViewEntity { get; }
        public Entity DataSource { get; }

        /// <summary>같은 월드에 속한 표시 상태와 데이터 소스를 묶습니다.</summary>
        /// <param name="world">뷰와 데이터가 속한 ECS 월드입니다.</param>
        /// <param name="view">화면 등록 키입니다.</param>
        /// <param name="viewEntity">화면의 상태를 보관하는 엔티티입니다.</param>
        /// <param name="dataSource">데이터 엔티티입니다. 데이터가 없으면 Entity.Null입니다.</param>
        internal UIOpenContext(Unity.Entities.World world, FixedString64Bytes view, Entity viewEntity, Entity dataSource)
        {
            World = world;
            View = view;
            ViewEntity = viewEntity;
            DataSource = dataSource;
        }
    }

    /// <summary>필요할 때 표시하는 화면 프리팹의 프로젝트 확장 지점입니다.</summary>
    public abstract class BaseUIView : MonoBehaviour
    {
        [SerializeField] private BaseUIAnimation animationPlayer;

        /// <summary>화면이 비활성인 동안 데이터를 가져와 준비합니다. 이 작업이 끝나면 Open을 호출합니다.</summary>
        /// <param name="context">현재 화면과 데이터 엔티티 정보입니다.</param>
        /// <param name="cancellation">준비 도중 닫기나 종료가 요청되면 취소됩니다.</param>
        /// <returns>데이터와 바인딩이 준비되었을 때 끝나는 작업입니다.</returns>
        /// <remarks>첫 호출에는 Awake와 OnEnable 이전일 수 있습니다. 필요한 참조는 직렬화 필드 또는 이 함수에서 준비합니다.</remarks>
        protected internal virtual Task PreOpen(UIOpenContext context, CancellationToken cancellation)
            => Task.CompletedTask;

        /// <summary>준비가 끝난 화면을 활성화한 직후 화면 동작과 입력 연결을 시작합니다.</summary>
        /// <param name="context">준비에 사용한 문맥입니다.</param>
        protected internal virtual void Open(UIOpenContext context) { }

        /// <summary>열기 또는 닫기 연출이 완료되는 시점을 프로젝트에서 결정합니다.</summary>
        /// <param name="phase">열기 또는 닫기 연출입니다.</param>
        /// <param name="cancellation">연출 중단 요청입니다.</param>
        /// <returns>다음 수명 단계로 진행할 수 있을 때 끝나는 작업입니다.</returns>
        protected internal virtual Task UIAni(UIAnimationPhase phase, CancellationToken cancellation)
            => animationPlayer != null ? animationPlayer.PlayAsync(phase, cancellation) : Task.CompletedTask;

        /// <summary>열려 있는 화면의 데이터 표시를 갱신합니다.</summary>
        /// <param name="context">새 데이터 엔티티가 반영된 문맥입니다.</param>
        protected internal virtual void Refresh(UIOpenContext context) { }

        /// <summary>닫기 연출을 시작하기 직전에 입력이나 외부 호출을 정리합니다.</summary>
        /// <param name="context">현재 표시 중인 화면의 문맥입니다.</param>
        protected internal virtual void PreClose(UIOpenContext context) { }

        /// <summary>화면 대여가 끝날 때 데이터 바인딩과 구독을 정리합니다. 중단된 준비에도 호출될 수 있습니다.</summary>
        /// <param name="context">마지막으로 사용한 화면 문맥입니다.</param>
        protected internal virtual void Close(UIOpenContext context) { }
    }
}
