using System;
using System.Collections.Generic;

namespace WorkflowKit.Network
{
    public sealed class NetworkInbox : IDisposable
    {
        private readonly INetworkTransport transport;
        private readonly Queue<byte[]> pending = new();
        private readonly int maximumPackets;
        private readonly int maximumPacketBytes;
        private bool disposed;
        public long DroppedPackets { get; private set; }

        /// <summary>전송 수신 이벤트에서 패킷을 안전하게 복사할 큐를 연결합니다.</summary>
        /// <param name="transport">수신 이벤트를 제공할 전송 구현입니다.</param>
        /// <param name="maximumPackets">대기할 최대 개수입니다.</param>
        /// <param name="maximumPacketBytes">패킷 하나의 최대 바이트 수입니다.</param>
        public NetworkInbox(INetworkTransport transport, int maximumPackets, int maximumPacketBytes)
        {
            this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
            if (maximumPackets < 1) throw new ArgumentOutOfRangeException(nameof(maximumPackets));
            if (maximumPacketBytes < 1) throw new ArgumentOutOfRangeException(nameof(maximumPacketBytes));
            this.maximumPackets = maximumPackets;
            this.maximumPacketBytes = maximumPacketBytes;
            transport.Received += OnReceive;
        }

        /// <summary>수신 스레드에서 소유권 있는 패킷 사본을 보관합니다.</summary>
        /// <param name="packet">복사할 전송 패킷입니다.</param>
        private void OnReceive(ArraySegment<byte> packet)
        {
            lock (pending)
            {
                if (disposed) return;
                if (packet.Array == null || packet.Count < 1 || packet.Count > maximumPacketBytes || pending.Count >= maximumPackets)
                {
                    DroppedPackets++;
                    return;
                }

                var copy = new byte[packet.Count];
                Buffer.BlockCopy(packet.Array, packet.Offset, copy, 0, copy.Length);
                pending.Enqueue(copy);
            }
        }

        /// <summary>먼저 수신한 패킷을 꺼냅니다.</summary>
        /// <param name="packet">호출자에게 소유권이 전달되는 복사본입니다.</param>
        /// <returns>읽은 패킷이 있으면 참입니다.</returns>
        public bool TryTake(out ArraySegment<byte> packet)
        {
            lock (pending)
            {
                if (pending.TryDequeue(out var bytes))
                {
                    packet = new ArraySegment<byte>(bytes);
                    return true;
                }
            }

            packet = default;
            return false;
        }

        /// <summary>수신 구독을 해제하고 대기 패킷을 폐기합니다.</summary>
        public void Dispose()
        {
            lock (pending)
            {
                if (disposed) return;
                disposed = true;
                pending.Clear();
            }

            transport.Received -= OnReceive;
        }
    }
}
