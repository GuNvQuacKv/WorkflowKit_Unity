using System;

namespace WorkflowKit.Network
{
    /// <summary>현재 앱 틱을 보내고 Local 또는 서버의 확정 시간을 요청합니다.</summary>
    [Serializable]
    public struct InitTimeSyncRequest
    {
        public long ClientTick;
    }

    /// <summary>초기 동기화에 사용할 확정 게임 틱을 담습니다.</summary>
    [Serializable]
    public struct InitTimeSyncResponse
    {
        public long Tick;
    }
}
