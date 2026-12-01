using Unity.Entities;

namespace WorkflowKit.Network
{
    public enum NetworkRequestStatus { Pending, Succeeded, Rejected, Cancelled, Failed }

    /// <summary>ECS에서 서버 연산 한 건의 실행 환경과 응답 상태를 확인할 수 있게 합니다.</summary>
    public struct NetworkRequestComponent : IComponentData
    {
        public NetworkEnvironment Environment;
        public NetworkRequestStatus Status;
        public long HttpStatusCode;
        internal Entity Owner;
    }
}
