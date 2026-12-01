using System;

namespace WorkflowKit.Network
{
    /// <summary>Init 1000번 시간 동기화 연산의 구조체 계약을 구현합니다.</summary>
    public abstract class BaseInitTimeSyncProtocol : BasePacketProtocol<InitTimeSyncRequest, InitTimeSyncResponse>
    {
        /// <summary>시간 동기화의 요청과 응답에 사용할 한 개의 연산 번호를 연결합니다.</summary>
        protected BaseInitTimeSyncProtocol() : base((int)InitPacketId.TimeSync) { }

        /// <summary>시간 동기화 요청을 검증하고 현재의 확정 게임 틱을 전달합니다.</summary>
        /// <param name="request">클라이언트가 보고한 현재 게임 틱입니다.</param>
        /// <returns>동기화에 적용할 게임 틱입니다.</returns>
        protected sealed override InitTimeSyncResponse ProcessRequest(in InitTimeSyncRequest request)
        {
            if (request.ClientTick < 0) throw new ArgumentOutOfRangeException(nameof(request));
            return new InitTimeSyncResponse { Tick = ReadTick() };
        }

        /// <summary>이 연산을 소유한 Local 또는 서버에서 현재 게임 틱을 읽습니다.</summary>
        /// <returns>시작부터의 경과 시간입니다. 한 틱은 1밀리초입니다.</returns>
        protected abstract long ReadTick();
    }
}
