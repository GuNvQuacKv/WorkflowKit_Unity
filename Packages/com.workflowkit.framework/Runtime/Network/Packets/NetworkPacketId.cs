using System;

namespace WorkflowKit.Network
{
    /// <summary>공통 패킷 번호를 천 단위로 구분합니다.</summary>
    public enum NetworkPacketBand
    {
        Init = 1000
    }

    /// <summary>초기 연결 과정에서 교환하는 연산 번호입니다.</summary>
    public enum InitPacketId
    {
        TimeSync = (int)NetworkPacketBand.Init
    }

    /// <summary>같은 연산 번호의 패킷이 요청, 응답, 단방향 통지 중 무엇인지 나타냅니다.</summary>
    public enum NetworkPacketKind : byte
    {
        Request = 1,
        Response = 2,
        Notification = 3
    }

    /// <summary>프로젝트 패킷 번호가 어느 천 단위 대역에 있는지 확인합니다.</summary>
    public static class NetworkPacketId
    {
        public const int BandSize = 1000;

        /// <summary>패킷 번호가 속하는 대역의 첫 번호를 구합니다.</summary>
        /// <param name="packetId">1000 이상인 공통 또는 프로젝트 연산 번호입니다.</param>
        /// <returns>예를 들어 1000과 1001은 모두 1000 대역입니다.</returns>
        public static int GetBandStart(int packetId)
        {
            if (packetId < BandSize) throw new ArgumentOutOfRangeException(nameof(packetId));
            return packetId - packetId % BandSize;
        }
    }
}
