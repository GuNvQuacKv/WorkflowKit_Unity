using System;
using System.Threading;
using System.Threading.Tasks;

namespace WorkflowKit.Network
{
    public enum NetworkResponseStatus { None, Succeeded, Rejected }

    /// <summary>서버 연산의 성공 데이터 또는 거절 코드를 담는 JSON 응답입니다.</summary>
    [Serializable]
    public sealed class NetworkResponse<T>
    {
        public NetworkResponseStatus Status;
        public T Data;
        public string ErrorCode;

        /// <summary>서버 또는 Local 처리기가 확정한 성공 응답을 만듭니다.</summary>
        /// <param name="data">클라이언트가 표시하거나 적용할 결과입니다.</param>
        /// <returns>성공 응답입니다.</returns>
        public static NetworkResponse<T> Success(T data) => new() { Status = NetworkResponseStatus.Succeeded, Data = data };

        /// <summary>게임 규칙에 따라 요청을 거절하는 응답을 만듭니다.</summary>
        /// <param name="errorCode">클라이언트가 해석할 프로젝트 정의 오류 코드입니다.</param>
        /// <returns>거절 응답입니다.</returns>
        public static NetworkResponse<T> Reject(string errorCode)
        {
            if (string.IsNullOrWhiteSpace(errorCode)) throw new ArgumentException("거절 코드를 지정해 주세요.", nameof(errorCode));
            return new NetworkResponse<T> { Status = NetworkResponseStatus.Rejected, ErrorCode = errorCode };
        }
    }

    /// <summary>Local 처리기와 서버가 공유하는 연산 경로 및 요청, 응답 타입을 정의합니다.</summary>
    /// <typeparam name="TRequest">직렬화 가능한 요청 DTO입니다.</typeparam>
    /// <typeparam name="TResponse">직렬화 가능한 성공 결과 DTO입니다.</typeparam>
    public sealed class NetworkOperation<TRequest, TResponse>
    {
        public string Route { get; }

        /// <summary>클라이언트와 서버에서 사용할 상대 연산 경로를 저장합니다.</summary>
        /// <param name="route">슬래시로 구분한 경로입니다. 각 구간에 영문, 숫자, 점, 밑줄, 하이픈을 사용할 수 있습니다.</param>
        public NetworkOperation(string route)
        {
            if (string.IsNullOrEmpty(route)) throw new ArgumentException("연산 경로를 지정해 주세요.", nameof(route));
            foreach (string segment in route.Split('/'))
            {
                if (segment.Length == 0 || segment == "." || segment == "..")
                    throw new ArgumentException("비어 있거나 이동을 지시하는 경로 구간을 사용할 수 없습니다.", nameof(route));
                foreach (char character in segment)
                    if (!(character >= 'a' && character <= 'z') && !(character >= 'A' && character <= 'Z') &&
                        !(character >= '0' && character <= '9') && character != '-' && character != '_' && character != '.')
                        throw new ArgumentException("연산 경로에 사용할 수 없는 문자가 포함되어 있습니다.", nameof(route));
            }
            Route = route;
        }
    }

    /// <summary>게임 규칙을 실행하고 요청의 결과를 확정하는 처리기의 공통 기반입니다.</summary>
    /// <typeparam name="TRequest">연산에 전달할 요청 타입입니다.</typeparam>
    /// <typeparam name="TResponse">연산 결과를 담는 타입입니다.</typeparam>
    public abstract class BaseNetworkHandler<TRequest, TResponse>
    {
        /// <summary>권한을 가진 처리기에서 게임 연산을 실행합니다.</summary>
        /// <param name="request">공통 계약으로 역직렬화된 요청입니다.</param>
        /// <param name="cancellation">호출 중단 요청입니다.</param>
        /// <returns>확정된 연산 결과 또는 게임 규칙에 따른 거절입니다.</returns>
        public abstract Task<NetworkResponse<TResponse>> HandleAsync(TRequest request, CancellationToken cancellation);
    }

    /// <summary>공통 연산의 JSON 요청과 응답을 교환합니다.</summary>
    public interface INetworkRequestTransport
    {
        /// <summary>한 연산에 요청을 보내고 대응 응답을 반환합니다.</summary>
        /// <param name="route">공통 연산의 상대 경로입니다.</param>
        /// <param name="requestJson">요청 DTO를 직렬화한 JSON입니다.</param>
        /// <param name="cancellation">대기 또는 전송 중단 요청입니다.</param>
        /// <returns>공통 응답을 직렬화한 JSON입니다.</returns>
        Task<string> ExchangeAsync(string route, string requestJson, CancellationToken cancellation);
    }
}
