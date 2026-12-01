using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace WorkflowKit.Network
{
    /// <summary>서버와 같은 JSON 계약을 사용해 프로젝트 내부의 Local 연산을 호출합니다.</summary>
    public sealed class LocalNetworkRouter : INetworkRequestTransport
    {
        private readonly Dictionary<string, Func<string, CancellationToken, Task<string>>> handlers = new(StringComparer.Ordinal);

        /// <summary>연산 경로에 Local에서 실행할 처리기를 등록합니다.</summary>
        /// <typeparam name="TRequest">서버와 동일한 요청 타입입니다.</typeparam>
        /// <typeparam name="TResponse">서버와 동일한 응답 데이터 타입입니다.</typeparam>
        /// <param name="operation">요청과 응답 형식을 지정한 공통 연산입니다.</param>
        /// <param name="handler">Local에서 서버 연산 역할을 수행할 내부 클래스입니다.</param>
        public void Register<TRequest, TResponse>(NetworkOperation<TRequest, TResponse> operation,
            BaseNetworkHandler<TRequest, TResponse> handler)
        {
            if (operation == null) throw new ArgumentNullException(nameof(operation));
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            handlers.Add(operation.Route, async (json, cancellation) =>
            {
                var request = JsonUtility.FromJson<TRequest>(json);
                cancellation.ThrowIfCancellationRequested();
                var response = await handler.HandleAsync(request, cancellation);
                cancellation.ThrowIfCancellationRequested();
                if (response == null) throw new InvalidOperationException($"Local 처리기가 응답을 반환하지 않았습니다. {operation.Route}");
                return JsonUtility.ToJson(response);
            });
        }

        /// <summary>수신한 연산 경로에 해당하는 내부 처리기를 호출합니다.</summary>
        /// <param name="route">서버와 공유하는 연산 경로입니다.</param>
        /// <param name="requestJson">클라이언트가 보낼 요청 JSON입니다.</param>
        /// <param name="cancellation">Local 작업의 중단 요청입니다.</param>
        /// <returns>서버와 동일한 응답 계약으로 직렬화한 JSON입니다.</returns>
        public Task<string> ExchangeAsync(string route, string requestJson, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            if (!handlers.TryGetValue(route, out var handler))
                throw new InvalidOperationException($"등록된 Local 연산이 없습니다. {route}");
            return handler(requestJson, cancellation);
        }
    }
}
