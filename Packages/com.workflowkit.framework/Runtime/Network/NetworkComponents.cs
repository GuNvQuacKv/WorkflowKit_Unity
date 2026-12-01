using System;
using Unity.Collections;
using Unity.Entities;

namespace WorkflowKit.Network
{
    public struct NetworkMessageBufferElement : IBufferElementData
    {
        public int Type;
        public int Sequence;
        public NetworkPacketKind Kind;
        public FixedList512Bytes<byte> Data;
    }

    public struct NetworkSendRequestBufferElement : IBufferElementData
    {
        public NetworkMessageBufferElement Message;
        internal bool AwaitResponse;
    }

    public interface INetworkTransport
    {
        event Action<ArraySegment<byte>> Received;

        /// <summary>인코딩된 패킷을 전송 구현에 넘깁니다.</summary>
        /// <param name="packet">호출 중에 읽거나 복사할 패킷입니다.</param>
        void Send(ArraySegment<byte> packet);
    }

    public interface IMessageCodec
    {
        /// <summary>수신 패킷을 공통 메시지로 변환합니다.</summary>
        /// <param name="packet">전송 계층에서 받아 검증할 바이트입니다.</param>
        /// <param name="message">성공 시 월드로 전달할 메시지입니다.</param>
        /// <returns>읽을 수 있는 패킷이면 참입니다.</returns>
        bool TryDecode(ArraySegment<byte> packet, out NetworkMessageBufferElement message);

        /// <summary>공통 메시지를 서버 전송 형식으로 변환합니다.</summary>
        /// <param name="message">송신 메시지입니다.</param>
        /// <param name="packet">성공 시 전달할 전송 바이트입니다.</param>
        /// <returns>인코딩할 수 있는 메시지이면 참입니다.</returns>
        bool TryEncode(in NetworkMessageBufferElement message, out ArraySegment<byte> packet);
    }
}
