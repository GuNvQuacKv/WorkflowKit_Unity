using System;
using System.Buffers.Binary;

namespace WorkflowKit.Network
{
    /// <summary>게임 패킷 프레임을 네트워크 바이트 순서로 인코딩합니다.</summary>
    public sealed class NetworkPacketCodec : IMessageCodec
    {
        public const byte Version = 1;
        public const int HeaderSize = 12;
        private const int KindOffset = 1;
        private const int IdOffset = 2;
        private const int SequenceOffset = 6;
        private const int LengthOffset = 10;

        /// <summary>버전, 종류, 패킷 번호, 요청 식별자, 본문 길이와 본문을 쓸 프레임을 만듭니다.</summary>
        /// <param name="message">보낼 패킷과 본문입니다.</param>
        /// <param name="packet">헤더와 본문을 담은 바이트 배열입니다.</param>
        /// <returns>패킷의 식별자가 유효하고 인코딩했으면 참입니다.</returns>
        public bool TryEncode(in NetworkMessageBufferElement message, out ArraySegment<byte> packet)
        {
            packet = default;
            if (message.Type < NetworkPacketId.BandSize || !IsValidSequence(message.Kind, message.Sequence))
                return false;

            int length = message.Data.Length;
            var bytes = new byte[HeaderSize + length];
            bytes[0] = Version;
            bytes[KindOffset] = (byte)message.Kind;
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(IdOffset), message.Type);
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(SequenceOffset), message.Sequence);
            BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(LengthOffset), (ushort)length);

            for (int i = 0; i < length; i++) bytes[HeaderSize + i] = message.Data[i];
            packet = new ArraySegment<byte>(bytes);
            return true;
        }

        /// <summary>헤더와 본문 경계를 검증한 프레임만 ECS 메시지로 변환합니다.</summary>
        /// <param name="packet">전송 계층이 완성된 패킷 하나를 전달한 배열 구간입니다.</param>
        /// <param name="message">변환한 ECS 패킷입니다.</param>
        /// <returns>지원 버전, 패킷 종류와 길이가 유효하면 참입니다.</returns>
        public bool TryDecode(ArraySegment<byte> packet, out NetworkMessageBufferElement message)
        {
            message = default;
            if (packet.Array == null || packet.Count < HeaderSize) return false;

            var bytes = packet.Array.AsSpan(packet.Offset, packet.Count);
            if (bytes[0] != Version) return false;
            var kind = (NetworkPacketKind)bytes[KindOffset];
            int id = BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(IdOffset));
            int sequence = BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(SequenceOffset));
            int length = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(LengthOffset));
            if (id < NetworkPacketId.BandSize || !IsValidSequence(kind, sequence) ||
                length > message.Data.Capacity || length != bytes.Length - HeaderSize) return false;

            message.Type = id;
            message.Sequence = sequence;
            message.Kind = kind;
            for (int i = 0; i < length; i++) message.Data.Add(bytes[HeaderSize + i]);
            return true;
        }

        /// <summary>패킷 종류에 맞는 요청 식별자인지 검사합니다.</summary>
        /// <param name="kind">요청, 응답 또는 통지입니다.</param>
        /// <param name="sequence">요청과 응답을 연결하는 값입니다. 통지에 예약된 값은 0입니다.</param>
        /// <returns>해당 종류의 유효한 값이면 참입니다.</returns>
        private static bool IsValidSequence(NetworkPacketKind kind, int sequence) => kind switch
        {
            NetworkPacketKind.Request or NetworkPacketKind.Response => sequence > 0,
            NetworkPacketKind.Notification => sequence == 0,
            _ => false
        };
    }
}
