using System;
using System.Collections.Generic;

namespace WorkflowKit.Network
{
    /// <summary>ECS 송신 요청을 Local 내부 프로토콜로 처리해 일반 수신 경로에 응답을 넣습니다.</summary>
    public sealed class LocalPacketTransport : INetworkTransport
    {
        private readonly IMessageCodec codec;
        private readonly Dictionary<int, BasePacketProtocol> protocols = new();
        public event Action<ArraySegment<byte>> Received;

        /// <summary>Local 처리기와 클라이언트가 사용할 프레임 코덱을 연결합니다.</summary>
        /// <param name="codec">전송과 응답에 공통으로 사용할 코덱입니다.</param>
        public LocalPacketTransport(IMessageCodec codec)
        {
            this.codec = codec ?? throw new ArgumentNullException(nameof(codec));
        }

        /// <summary>연산 번호에 하나의 Local 프로토콜을 등록합니다.</summary>
        /// <param name="protocol">해당 번호의 요청을 처리할 프로토콜입니다.</param>
        public void Register(BasePacketProtocol protocol)
        {
            if (protocol == null) throw new ArgumentNullException(nameof(protocol));
            protocols.Add(protocol.PacketId, protocol);
        }

        /// <summary>송신 큐에서 넘어온 요청을 처리하고 응답 바이트를 수신 이벤트에 전달합니다.</summary>
        /// <param name="packet">인코딩된 패킷 하나입니다.</param>
        public void Send(ArraySegment<byte> packet)
        {
            if (!codec.TryDecode(packet, out var request) || !protocols.TryGetValue(request.Type, out var protocol))
                throw new InvalidOperationException("Local에 등록된 패킷 요청과 코덱을 확인해 주세요.");

            var reply = protocol.Process(in request);
            if (!codec.TryEncode(in reply, out var response))
                throw new InvalidOperationException($"Local 응답을 인코딩할 수 없습니다. {reply.Type}");
            Received?.Invoke(response);
        }
    }
}
