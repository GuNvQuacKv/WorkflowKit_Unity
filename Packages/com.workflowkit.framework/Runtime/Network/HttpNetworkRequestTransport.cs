using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace WorkflowKit.Network
{
    /// <summary>게임 규칙 응답을 받기 전에 발생한 연결 또는 HTTP 전송 오류입니다.</summary>
    public sealed class NetworkTransportException : Exception
    {
        public long StatusCode { get; }

        /// <summary>호출한 연산의 전송 오류 정보를 담습니다.</summary>
        /// <param name="statusCode">HTTP 응답 코드입니다. 서버 응답을 받지 못했다면 0입니다.</param>
        /// <param name="message">전송 오류를 설명합니다.</param>
        public NetworkTransportException(long statusCode, string message) : base(message) => StatusCode = statusCode;
    }

    /// <summary>선택한 서버에 UnityWebRequest로 JSON POST 요청을 전송합니다.</summary>
    public sealed class HttpNetworkRequestTransport : INetworkRequestTransport
    {
        private readonly NetworkConfiguration configuration;
        private readonly Func<string> accessToken;

        /// <summary>원격 엔드포인트와 요청 시점에 조회할 인증 토큰을 연결합니다.</summary>
        /// <param name="configuration">서버 주소와 제한 시간입니다.</param>
        /// <param name="accessToken">Bearer 토큰을 반환합니다. 인증이 필요 없으면 생략합니다.</param>
        public HttpNetworkRequestTransport(NetworkConfiguration configuration, Func<string> accessToken = null)
        {
            this.configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
            if (configuration.BaseUri == null) throw new ArgumentException("HTTP 전송에는 원격 서버 설정이 필요합니다.", nameof(configuration));
            this.accessToken = accessToken;
        }

        /// <summary>선택한 서버에 JSON을 전송하고 성공한 HTTP 응답의 본문을 읽습니다.</summary>
        /// <param name="route">서버의 상대 연산 경로입니다.</param>
        /// <param name="requestJson">UTF-8로 전송할 요청입니다.</param>
        /// <param name="cancellation">전송을 중단할 토큰입니다.</param>
        /// <returns>서버가 반환한 JSON입니다.</returns>
        public async Task<string> ExchangeAsync(string route, string requestJson, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            var endpoint = new Uri(configuration.BaseUri, route);
            if (!configuration.BaseUri.IsBaseOf(endpoint))
                throw new ArgumentException("연산 경로는 구성한 서버 기본 URL 아래에 있어야 합니다.", nameof(route));

            using var request = new UnityWebRequest(endpoint, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(requestJson)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = configuration.TimeoutSeconds,
                redirectLimit = 0
            };
            request.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            request.SetRequestHeader("Accept", "application/json");
            string token = accessToken?.Invoke();
            if (!string.IsNullOrEmpty(token)) request.SetRequestHeader("Authorization", $"Bearer {token}");

            try { await AwaitAsync(request.SendWebRequest(), cancellation); }
            catch (OperationCanceledException) { request.Abort(); throw; }

            if (request.result != UnityWebRequest.Result.Success || request.responseCode < 200 || request.responseCode >= 300)
                throw new NetworkTransportException(request.responseCode, $"서버 요청에 실패했습니다. {route} ({request.error})");
            return request.downloadHandler.text;
        }

        /// <summary>전송 완료 또는 취소를 Unity 메인 스레드에 전달합니다.</summary>
        /// <param name="operation">Unity가 실행 중인 HTTP 요청입니다.</param>
        /// <param name="cancellation">전송 중단 요청입니다.</param>
        /// <returns>전송 완료까지 기다리는 작업입니다.</returns>
        private static async Task AwaitAsync(UnityWebRequestAsyncOperation operation, CancellationToken cancellation)
        {
            if (operation.isDone)
            {
                cancellation.ThrowIfCancellationRequested();
                return;
            }
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Completed(AsyncOperation _) => completion.TrySetResult(true);
            operation.completed += Completed;
            try
            {
                using var registration = cancellation.Register(() => completion.TrySetCanceled(cancellation));
                await completion.Task;
                cancellation.ThrowIfCancellationRequested();
            }
            finally { operation.completed -= Completed; }
        }
    }
}
