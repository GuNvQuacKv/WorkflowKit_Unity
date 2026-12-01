using System;
using Unity.Collections;

namespace WorkflowKit.Network
{
    /// <summary>한 연산 번호로 요청을 처리하고, 같은 번호와 요청 식별자로 응답합니다.</summary>
    public abstract class BasePacketProtocol
    {
        public int PacketId { get; }

        /// <summary>이 프로토콜이 읽고 응답할 연산 번호를 지정합니다.</summary>
        /// <param name="packetId">공통 또는 프로젝트 Enum의 패킷 번호입니다.</param>
        protected BasePacketProtocol(int packetId)
        {
            if (packetId < NetworkPacketId.BandSize) throw new ArgumentOutOfRangeException(nameof(packetId));
            PacketId = packetId;
        }

        /// <summary>요청을 검증하고 같은 번호와 식별자의 응답 패킷을 구성합니다.</summary>
        /// <param name="request">프로젝트 연산에 전달할 요청 패킷입니다.</param>
        /// <returns>같은 호출을 식별할 수 있는 응답 패킷입니다.</returns>
        public NetworkMessageBufferElement Process(in NetworkMessageBufferElement request)
        {
            if (request.Type != PacketId || request.Kind != NetworkPacketKind.Request || request.Sequence <= 0)
                throw new ArgumentException("프로토콜에 등록된 요청 종류, 번호와 식별자를 확인해 주세요.", nameof(request));

            return new NetworkMessageBufferElement
            {
                Type = PacketId,
                Kind = NetworkPacketKind.Response,
                Sequence = request.Sequence,
                Data = ProcessPayload(in request.Data)
            };
        }

        /// <summary>요청 본문을 검증하고 프로젝트에서 계산한 응답 본문을 만듭니다.</summary>
        /// <param name="payload">요청 패킷의 본문입니다.</param>
        /// <returns>응답 패킷에 전달할 본문입니다.</returns>
        protected abstract FixedList512Bytes<byte> ProcessPayload(in FixedList512Bytes<byte> payload);
    }

    /// <summary>JSON 본문을 구조체로 읽고 프로젝트 연산 결과를 같은 형식으로 반환합니다.</summary>
    /// <typeparam name="TRequest">연산에서 읽을 직렬화 가능한 요청 구조체입니다.</typeparam>
    /// <typeparam name="TResponse">연산이 반환할 직렬화 가능한 응답 구조체입니다.</typeparam>
    public abstract class BasePacketProtocol<TRequest, TResponse> : BasePacketProtocol
        where TRequest : struct where TResponse : struct
    {
        /// <summary>이 구조체 쌍으로 통신할 공통 연산 번호를 등록합니다.</summary>
        /// <param name="packetId">요청과 응답이 공유할 번호입니다.</param>
        protected BasePacketProtocol(int packetId) : base(packetId) { }

        /// <summary>요청 JSON과 응답 JSON 사이에서 내부 연산을 실행합니다.</summary>
        /// <param name="payload">요청 구조체를 인코딩한 JSON입니다.</param>
        /// <returns>연산 응답을 인코딩한 JSON입니다.</returns>
        protected sealed override FixedList512Bytes<byte> ProcessPayload(in FixedList512Bytes<byte> payload)
        {
            var request = NetworkPacketJson.Decode<TRequest>(in payload);
            var response = ProcessRequest(in request);
            return NetworkPacketJson.Encode(in response);
        }

        /// <summary>읽은 요청으로 프로젝트 연산의 응답을 만듭니다.</summary>
        /// <param name="request">JSON에서 복원한 요청 구조체입니다.</param>
        /// <returns>서버 또는 Local 내부 처리기가 확정한 응답 구조체입니다.</returns>
        protected abstract TResponse ProcessRequest(in TRequest request);
    }
}
