using System;

namespace WorkflowKit.Network
{
    public enum NetworkEnvironment { Local, Dev, Alpha, Beta, Live }

    /// <summary>앱 시작 시 연결할 연산 환경과 원격 엔드포인트를 지정합니다.</summary>
    public sealed class NetworkConfiguration
    {
        public NetworkEnvironment Environment { get; }
        public Uri BaseUri { get; }
        public int TimeoutSeconds { get; }

        /// <summary>선택한 환경의 연결 설정을 검사하고 보관합니다.</summary>
        /// <param name="environment">실행할 환경입니다. Local은 서버 주소를 사용하지 않습니다.</param>
        /// <param name="dev">개발 서버의 기본 URL입니다.</param>
        /// <param name="alpha">알파 서버의 기본 URL입니다.</param>
        /// <param name="beta">베타 서버의 기본 URL입니다.</param>
        /// <param name="live">운영 서버의 기본 URL입니다.</param>
        /// <param name="timeoutSeconds">원격 요청을 기다릴 최대 초입니다.</param>
        public NetworkConfiguration(NetworkEnvironment environment = NetworkEnvironment.Local, string dev = null,
            string alpha = null, string beta = null, string live = null, int timeoutSeconds = 15)
        {
            if (timeoutSeconds < 1) throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
            Environment = environment;
            TimeoutSeconds = timeoutSeconds;
            string address = environment switch
            {
                NetworkEnvironment.Local => null,
                NetworkEnvironment.Dev => dev,
                NetworkEnvironment.Alpha => alpha,
                NetworkEnvironment.Beta => beta,
                NetworkEnvironment.Live => live,
                _ => throw new ArgumentOutOfRangeException(nameof(environment))
            };
            if (environment == NetworkEnvironment.Local) return;
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host) ||
                uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                throw new ArgumentException($"서버 기본 URL을 확인해 주세요. {environment}", nameof(environment));
            if (uri.Scheme != Uri.UriSchemeHttps &&
                !(environment == NetworkEnvironment.Dev && uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp))
                throw new ArgumentException("원격 서버에는 HTTPS를 사용합니다. Dev의 루프백에서는 HTTP를 사용할 수 있습니다.", nameof(environment));
            BaseUri = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/", UriKind.Absolute);
        }
    }
}
