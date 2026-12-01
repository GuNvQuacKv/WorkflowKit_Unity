using System;
using WorkflowKit.Core;

namespace WorkflowKit.Network
{
    /// <summary>요청 응답과 선택적 실시간 패킷 송수신을 월드에 연결합니다.</summary>
    public sealed class NetworkModule : IFrameworkModule
    {
        private readonly INetworkTransport transport;
        private readonly IMessageCodec codec;
        private readonly Action<NetworkMessageBufferElement> receive;
        private readonly NetworkEnvironment environment;
        private readonly INetworkRequestTransport requests;

        /// <summary>실시간 패킷의 전송, 코덱, 수신 처리를 연결합니다.</summary>
        /// <param name="transport">게임에서 연결을 관리하는 전송 구현입니다.</param>
        /// <param name="codec">서버 패킷 변환기입니다.</param>
        /// <param name="receive">ECS 수신 단계에서 호출할 처리 함수입니다.</param>
        public NetworkModule(INetworkTransport transport, IMessageCodec codec, Action<NetworkMessageBufferElement> receive)
        {
            this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
            this.codec = codec ?? throw new ArgumentNullException(nameof(codec));
            this.receive = receive ?? throw new ArgumentNullException(nameof(receive));
        }

        /// <summary>선택한 환경에 따라 Local 처리기 또는 원격 HTTP 연결을 구성합니다.</summary>
        /// <param name="configuration">프로젝트가 사용할 서버 환경과 URL 설정입니다.</param>
        /// <param name="local">Local에서 게임 연산을 맡을 등록기입니다. 생략하면 빈 등록기를 만듭니다.</param>
        /// <param name="accessToken">원격 연결의 Bearer 토큰을 조회할 함수입니다.</param>
        public NetworkModule(NetworkConfiguration configuration, LocalNetworkRouter local = null, Func<string> accessToken = null)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            environment = configuration.Environment;
            requests = environment == NetworkEnvironment.Local
                ? local ?? new LocalNetworkRouter()
                : new HttpNetworkRequestTransport(configuration, accessToken);
        }

        /// <summary>프로젝트가 선택한 요청 전송을 패킷 송수신과 함께 등록할 수 있게 구성합니다.</summary>
        /// <param name="environment">이 요청 전송의 실행 환경입니다.</param>
        /// <param name="requests">공통 연산 JSON을 교환할 전송 구현입니다.</param>
        /// <param name="packets">실시간 패킷 연결입니다. 사용할 경우 코덱을 함께 지정합니다.</param>
        /// <param name="codec">실시간 패킷 코덱입니다.</param>
        /// <param name="receive">요청 응답 외 패킷을 월드에서 적용할 선택적 함수입니다.</param>
        public NetworkModule(NetworkEnvironment environment, INetworkRequestTransport requests,
            INetworkTransport packets = null, IMessageCodec codec = null, Action<NetworkMessageBufferElement> receive = null)
        {
            this.environment = environment;
            this.requests = requests ?? throw new ArgumentNullException(nameof(requests));
            if (packets == null && codec == null && receive == null) return;
            transport = packets ?? throw new ArgumentNullException(nameof(packets));
            this.codec = codec ?? throw new ArgumentNullException(nameof(codec));
            this.receive = receive;
        }

        /// <summary>연산 결과와 패킷이 각 ECS 수신 단계에서 처리되도록 등록합니다.</summary>
        /// <param name="context">네트워크를 소유할 월드 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            if (requests != null)
            {
                var client = new NetworkRequestClient(environment, requests);
                context.Services.Register(client, true);
                if (requests is LocalNetworkRouter local) context.Services.Register(local);
                var manager = new NetworkRequestManager(context, client);
                context.Services.Register(manager, true);
                context.AddTick(FrameworkPhase.Receive, manager.Receive);
            }

            if (transport != null) RegisterPackets(context);
        }

        /// <summary>기존 패킷 수신함, 송신 큐와 메시지 처리를 월드에 연결합니다.</summary>
        /// <param name="context">패킷 큐를 생성하는 등록 범위입니다.</param>
        private void RegisterPackets(ModuleContext context)
        {
            var inbox = new NetworkInbox(transport, 256, 1024 * 64);
            context.Services.Register(inbox, true);
            NetworkPacketManager manager = null;
            var outgoing = context.AddQueue<NetworkSendRequestBufferElement>(FrameworkPhase.Present,
                request => manager.Send(request));
            manager = new NetworkPacketManager(context, transport, codec, outgoing);
            context.Services.Register(manager, true);

            EcsQueue<NetworkMessageBufferElement> incoming = null;
            context.AddTick(FrameworkPhase.Receive, () =>
            {
                for (int i = 0; i < 64 && inbox.TryTake(out var packet); i++)
                {
                    if (codec.TryDecode(packet, out var message))
                        incoming.TryEnqueue(message);
                }
            });
            incoming = context.AddQueue<NetworkMessageBufferElement>(FrameworkPhase.Receive, message =>
            {
                if (!manager.HandleResponse(message)) receive?.Invoke(message);
            });
            context.AddTick(FrameworkPhase.Receive, manager.Expire);
        }
    }
}
