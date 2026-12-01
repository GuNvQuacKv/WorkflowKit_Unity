using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace WorkflowKit.Network
{
    /// <summary>메인 스레드에서 같은 호출 방식으로 Local 또는 원격 서버의 게임 연산을 요청합니다.</summary>
    public sealed class NetworkRequestClient : IDisposable
    {
        private readonly INetworkRequestTransport transport;
        private readonly CancellationTokenSource stopping = new();
        private bool disposed;
        public NetworkEnvironment Environment { get; }

        /// <summary>프로젝트가 선택한 환경과 해당 환경의 전송 구현을 연결합니다.</summary>
        /// <param name="environment">현재 연산을 맡는 환경입니다.</param>
        /// <param name="transport">공통 JSON 요청과 응답을 교환할 구현입니다.</param>
        public NetworkRequestClient(NetworkEnvironment environment, INetworkRequestTransport transport)
        {
            Environment = environment;
            this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
        }

        /// <summary>요청 DTO를 전송하고 게임 연산 응답을 읽습니다. 게임 규칙 거절은 정상 응답으로 전달합니다.</summary>
        /// <typeparam name="TRequest">직렬화 가능한 요청 DTO 타입입니다.</typeparam>
        /// <typeparam name="TResponse">직렬화 가능한 성공 결과 DTO 타입입니다.</typeparam>
        /// <param name="operation">호출할 연산 경로와 DTO 타입입니다.</param>
        /// <param name="request">서버 또는 Local 처리기에 전달할 입력입니다.</param>
        /// <param name="cancellation">호출자가 결과를 더 이상 기다리지 않을 때 취소합니다.</param>
        /// <returns>연산의 성공 또는 거절 응답입니다.</returns>
        public async Task<NetworkResponse<TResponse>> SendAsync<TRequest, TResponse>(
            NetworkOperation<TRequest, TResponse> operation, TRequest request, CancellationToken cancellation = default)
        {
            if (disposed) throw new ObjectDisposedException(nameof(NetworkRequestClient));
            if (operation == null) throw new ArgumentNullException(nameof(operation));
            if (request is null) throw new ArgumentNullException(nameof(request));
            cancellation.ThrowIfCancellationRequested();
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, stopping.Token);
            string json = await transport.ExchangeAsync(operation.Route, JsonUtility.ToJson(request), linked.Token);
            linked.Token.ThrowIfCancellationRequested();

            var response = JsonUtility.FromJson<NetworkResponse<TResponse>>(json);
            if (response?.Status == NetworkResponseStatus.Succeeded) return response;
            if (response?.Status == NetworkResponseStatus.Rejected && !string.IsNullOrWhiteSpace(response.ErrorCode)) return response;
            throw new InvalidOperationException($"응답 상태 또는 오류 코드가 공통 계약과 일치하지 않습니다. {operation.Route}");
        }

        /// <summary>이 월드가 보낸 요청의 결과 대기를 취소합니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { stopping.Cancel(); }
            finally { stopping.Dispose(); }
        }
    }
}
