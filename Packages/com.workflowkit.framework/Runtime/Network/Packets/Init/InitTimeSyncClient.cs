using System;
using System.Threading;
using System.Threading.Tasks;
using WorkflowKit.Core;

namespace WorkflowKit.Network
{
    /// <summary>Init 시간 응답을 ECS 수신 단계에서 Core의 앱 시간에 반영합니다.</summary>
    public sealed class InitTimeSyncClient
    {
        private readonly NetworkPacketManager packets;
        private readonly GameClock clock;

        /// <summary>패킷 처리기와 동기화할 앱 시계를 연결합니다.</summary>
        /// <param name="packets">Init 패킷을 송수신할 매니저입니다.</param>
        /// <param name="clock">응답을 적용할 Core 시계입니다.</param>
        public InitTimeSyncClient(NetworkPacketManager packets, GameClock clock)
        {
            this.packets = packets ?? throw new ArgumentNullException(nameof(packets));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>동기화 응답을 앱 시계에 반영할 때까지 게임 입력을 마스킹합니다.</summary>
        /// <param name="cancellation">시간 동기화 요청의 대기를 취소할 때 사용합니다.</param>
        /// <returns>앱 시계에 반영한 시간 응답입니다.</returns>
        public Task<InitTimeSyncResponse> Sync(CancellationToken cancellation = default)
            => packets.Process<InitTimeSyncRequest, InitTimeSyncResponse>((int)InitPacketId.TimeSync,
                new InitTimeSyncRequest { ClientTick = clock.Tick }, cancellation: cancellation, onResponse: Apply);

        /// <summary>게임 입력을 계속 받으면서 동기화 응답을 앱 시계에 반영합니다.</summary>
        /// <param name="cancellation">시간 동기화 요청의 대기를 취소할 때 사용합니다.</param>
        /// <returns>앱 시계에 반영한 시간 응답입니다.</returns>
        public Task<InitTimeSyncResponse> SyncAsync(CancellationToken cancellation = default)
            => packets.ProcessAsync<InitTimeSyncRequest, InitTimeSyncResponse>((int)InitPacketId.TimeSync,
                new InitTimeSyncRequest { ClientTick = clock.Tick }, cancellation: cancellation, onResponse: Apply);

        /// <summary>수신한 확정 틱으로 Core의 현재 시간을 맞춥니다.</summary>
        /// <param name="response">Init 시간 동기화의 응답입니다.</param>
        private void Apply(InitTimeSyncResponse response) => clock.ApplyTick(response.Tick);
    }
}
