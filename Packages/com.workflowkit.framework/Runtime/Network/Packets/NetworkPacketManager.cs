using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using WorkflowKit.Core;

namespace WorkflowKit.Network
{
    /// <summary>메인 스레드에서 ECS 큐로 요청하고 응답을 연결하며 필요한 동안 게임 입력을 마스킹합니다.</summary>
    public sealed class NetworkPacketManager : IDisposable
    {
        private sealed class Pending
        {
            public int PacketId;
            public double Deadline;
            public CancellationToken Cancellation;
            public bool Sent;
            public bool BlocksInput;
            public Action<NetworkMessageBufferElement> OnResponse;
            public readonly TaskCompletionSource<NetworkMessageBufferElement> Completion =
                new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private const int MaxPending = 256;
        private readonly Unity.Entities.World world;
        private readonly Entity inputMask;
        private readonly INetworkTransport transport;
        private readonly IMessageCodec codec;
        private readonly EcsQueue<NetworkSendRequestBufferElement> outgoing;
        private readonly Dictionary<int, Pending> pending = new();
        private readonly List<int> expired = new();
        private int sequence;
        private int maskedRequests;
        private bool disposed;

        /// <summary>현재 월드의 전송 구현, 공통 코덱 및 송신 큐를 연결합니다.</summary>
        /// <param name="context">입력 마스크 엔티티의 수명을 소유할 월드 문맥입니다.</param>
        /// <param name="transport">인코딩된 패킷을 교환하는 구현입니다.</param>
        /// <param name="codec">프레임과 ECS 패킷을 변환합니다.</param>
        /// <param name="outgoing">Present 단계에 소비할 ECS 송신 큐입니다.</param>
        internal NetworkPacketManager(ModuleContext context, INetworkTransport transport, IMessageCodec codec,
            EcsQueue<NetworkSendRequestBufferElement> outgoing)
        {
            this.transport = transport;
            this.codec = codec;
            this.outgoing = outgoing;
            world = context.World;
            inputMask = context.Entities.Create(typeof(InputMaskComponent));
            SetInputMask(false);
        }

        /// <summary>ECS 큐로 요청하고 응답을 처리할 때까지 게임 입력을 마스킹합니다.</summary>
        /// <param name="packetId">요청과 응답이 공유할 공통 연산 번호입니다.</param>
        /// <param name="payload">보낼 본문입니다. 생략하면 비어 있습니다.</param>
        /// <param name="timeoutSeconds">대기열 진입부터 기다릴 최대 초입니다.</param>
        /// <param name="cancellation">응답 대기를 취소할 토큰입니다.</param>
        /// <param name="onResponse">마스크를 해제하기 전에 ECS 수신 단계에서 응답을 반영할 함수입니다.</param>
        /// <returns>수신 단계에서 처리가 끝날 때 완료되는 응답 작업입니다.</returns>
        public Task<NetworkMessageBufferElement> Process(int packetId, FixedList512Bytes<byte> payload = default,
            double timeoutSeconds = 5, CancellationToken cancellation = default,
            Action<NetworkMessageBufferElement> onResponse = null)
            => Enqueue(packetId, payload, timeoutSeconds, cancellation, onResponse, blockInput: true);

        /// <summary>게임 입력을 계속 받으면서 ECS 큐에 요청을 넣고 응답을 기다립니다.</summary>
        /// <param name="packetId">요청과 응답이 공유할 공통 연산 번호입니다.</param>
        /// <param name="payload">보낼 본문입니다. 생략하면 비어 있습니다.</param>
        /// <param name="timeoutSeconds">대기열 진입부터 기다릴 최대 초입니다.</param>
        /// <param name="cancellation">응답 대기를 취소할 토큰입니다.</param>
        /// <param name="onResponse">ECS 수신 단계에서 응답을 반영할 함수입니다.</param>
        /// <returns>수신 단계에서 처리가 끝날 때 완료되는 응답 작업입니다.</returns>
        public Task<NetworkMessageBufferElement> ProcessAsync(int packetId, FixedList512Bytes<byte> payload = default,
            double timeoutSeconds = 5, CancellationToken cancellation = default,
            Action<NetworkMessageBufferElement> onResponse = null)
            => Enqueue(packetId, payload, timeoutSeconds, cancellation, onResponse, blockInput: false);

        /// <summary>요청 구조체를 JSON으로 보내고 입력을 마스킹한 채 응답 구조체를 기다립니다.</summary>
        /// <typeparam name="TRequest">직렬화 가능한 요청 구조체입니다.</typeparam>
        /// <typeparam name="TResponse">직렬화 가능한 응답 구조체입니다.</typeparam>
        /// <param name="packetId">요청과 응답이 공유하는 번호입니다.</param>
        /// <param name="request">인코딩할 요청입니다.</param>
        /// <param name="timeoutSeconds">수신을 기다릴 최대 초입니다.</param>
        /// <param name="cancellation">대기를 취소할 토큰입니다.</param>
        /// <param name="onResponse">입력 마스크를 내리기 전에 응답 구조체를 적용할 함수입니다.</param>
        /// <returns>수신한 응답 구조체를 반환할 작업입니다.</returns>
        public Task<TResponse> Process<TRequest, TResponse>(int packetId, TRequest request,
            double timeoutSeconds = 5, CancellationToken cancellation = default, Action<TResponse> onResponse = null)
            where TRequest : struct where TResponse : struct
            => EnqueueJson<TRequest, TResponse>(packetId, request, timeoutSeconds, cancellation, onResponse, blockInput: true);

        /// <summary>요청 구조체를 JSON으로 보내고 게임 입력을 계속 받으며 응답 구조체를 기다립니다.</summary>
        /// <typeparam name="TRequest">직렬화 가능한 요청 구조체입니다.</typeparam>
        /// <typeparam name="TResponse">직렬화 가능한 응답 구조체입니다.</typeparam>
        /// <param name="packetId">요청과 응답이 공유하는 번호입니다.</param>
        /// <param name="request">인코딩할 요청입니다.</param>
        /// <param name="timeoutSeconds">수신을 기다릴 최대 초입니다.</param>
        /// <param name="cancellation">대기를 취소할 토큰입니다.</param>
        /// <param name="onResponse">ECS 수신 단계에서 응답 구조체를 적용할 함수입니다.</param>
        /// <returns>수신한 응답 구조체를 반환할 작업입니다.</returns>
        public Task<TResponse> ProcessAsync<TRequest, TResponse>(int packetId, TRequest request,
            double timeoutSeconds = 5, CancellationToken cancellation = default, Action<TResponse> onResponse = null)
            where TRequest : struct where TResponse : struct
            => EnqueueJson<TRequest, TResponse>(packetId, request, timeoutSeconds, cancellation, onResponse, blockInput: false);

        /// <summary>JSON 변환과 공통 요청 큐를 연결합니다.</summary>
        /// <typeparam name="TRequest">요청 구조체입니다.</typeparam>
        /// <typeparam name="TResponse">응답 구조체입니다.</typeparam>
        /// <param name="packetId">공통 연산 번호입니다.</param>
        /// <param name="request">인코딩할 요청 구조체입니다.</param>
        /// <param name="timeoutSeconds">응답 대기 제한입니다.</param>
        /// <param name="cancellation">응답 대기의 취소입니다.</param>
        /// <param name="onResponse">복원한 응답으로 실행할 수신 처리입니다.</param>
        /// <param name="blockInput">대기하는 동안 입력 마스크를 사용할지 지정합니다.</param>
        /// <returns>복원한 응답 구조체입니다.</returns>
        private async Task<TResponse> EnqueueJson<TRequest, TResponse>(int packetId, TRequest request,
            double timeoutSeconds, CancellationToken cancellation, Action<TResponse> onResponse, bool blockInput)
            where TRequest : struct where TResponse : struct
        {
            cancellation.ThrowIfCancellationRequested();
            var payload = NetworkPacketJson.Encode(in request);
            TResponse response = default;
            await Enqueue(packetId, payload, timeoutSeconds, cancellation, Read, blockInput);
            return response;

            void Read(NetworkMessageBufferElement message)
            {
                response = NetworkPacketJson.Decode<TResponse>(in message.Data);
                onResponse?.Invoke(response);
            }
        }

        /// <summary>요청을 하나의 ECS 송신 큐에 넣고 대기 상태를 등록합니다.</summary>
        /// <param name="packetId">보낼 패킷 번호입니다.</param>
        /// <param name="payload">보낼 패킷 본문입니다.</param>
        /// <param name="timeoutSeconds">실시간 기준으로 응답을 기다릴 최대 초입니다.</param>
        /// <param name="cancellation">대기 취소에 사용할 토큰입니다.</param>
        /// <param name="onResponse">수신 단계에서 결과를 적용할 선택적 함수입니다.</param>
        /// <param name="blockInput">이 요청을 기다리는 동안 게임 입력을 차단할지 지정합니다.</param>
        /// <returns>응답 처리의 완료 상태입니다.</returns>
        private Task<NetworkMessageBufferElement> Enqueue(int packetId, FixedList512Bytes<byte> payload,
            double timeoutSeconds, CancellationToken cancellation, Action<NetworkMessageBufferElement> onResponse,
            bool blockInput)
        {
            if (disposed) throw new ObjectDisposedException(nameof(NetworkPacketManager));
            if (packetId < NetworkPacketId.BandSize) throw new ArgumentOutOfRangeException(nameof(packetId));
            if (timeoutSeconds <= 0 || double.IsNaN(timeoutSeconds) || double.IsInfinity(timeoutSeconds))
                throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
            if (cancellation.IsCancellationRequested)
                return Task.FromCanceled<NetworkMessageBufferElement>(cancellation);
            if (pending.Count >= MaxPending)
                throw new InvalidOperationException("대기 중인 패킷 수가 처리 한도에 도달했습니다.");

            var message = MakeRequest(packetId, payload);
            var waiting = new Pending
            {
                PacketId = packetId,
                Deadline = Time.realtimeSinceStartupAsDouble + timeoutSeconds,
                Cancellation = cancellation,
                OnResponse = onResponse
            };
            pending.Add(message.Sequence, waiting);
            try
            {
                if (blockInput)
                {
                    if (maskedRequests == 0) SetInputMask(true);
                    maskedRequests++;
                    waiting.BlocksInput = true;
                }
                if (!outgoing.TryEnqueue(new NetworkSendRequestBufferElement { Message = message, AwaitResponse = true }))
                    throw new InvalidOperationException("ECS 패킷 송신 큐가 가득 찼거나 종료됐습니다.");
            }
            catch (Exception error)
            {
                pending.Remove(message.Sequence);
                ReleaseInputMask(waiting);
                waiting.Completion.TrySetException(error);
            }
            return waiting.Completion.Task;
        }

        /// <summary>송신 큐에서 받은 메시지를 인코딩해 전송합니다.</summary>
        /// <param name="request">전송할 ECS 패킷과 응답 대기 여부입니다.</param>
        internal void Send(NetworkSendRequestBufferElement request)
        {
            if (disposed) return;
            var message = request.Message;
            if (!request.AwaitResponse)
            {
                if (codec.TryEncode(in message, out var frame)) transport.Send(frame);
                return;
            }

            if (!pending.TryGetValue(message.Sequence, out var waiting) || waiting.PacketId != message.Type ||
                RemoveIfExpired(message.Sequence, waiting, Time.realtimeSinceStartupAsDouble)) return;
            waiting.Sent = true;
            try { transport.Send(Encode(in message)); }
            catch (Exception error)
            {
                if (pending.Remove(message.Sequence))
                {
                    ReleaseInputMask(waiting);
                    waiting.Completion.TrySetException(error);
                }
            }
        }

        /// <summary>수신 단계에서 유효한 응답을 해당 요청 호출에 한 번 전달합니다.</summary>
        /// <param name="message">수신 큐에서 디코딩한 메시지입니다.</param>
        /// <returns>요청 응답용 메시지이면 참입니다. 만료되거나 짝이 없는 응답도 여기서 소비합니다.</returns>
        internal bool HandleResponse(NetworkMessageBufferElement message)
        {
            if (message.Kind != NetworkPacketKind.Response) return false;
            if (!pending.TryGetValue(message.Sequence, out var waiting) || !waiting.Sent ||
                waiting.PacketId != message.Type) return true;
            if (RemoveIfExpired(message.Sequence, waiting, Time.realtimeSinceStartupAsDouble)) return true;

            pending.Remove(message.Sequence);
            try
            {
                waiting.OnResponse?.Invoke(message);
            }
            catch (Exception error)
            {
                waiting.Completion.TrySetException(error);
                return true;
            }
            finally { ReleaseInputMask(waiting); }
            waiting.Completion.TrySetResult(message);
            return true;
        }

        /// <summary>수신 단계에서 취소되거나 제한 시간이 지난 요청을 정리합니다.</summary>
        internal void Expire()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            foreach (var pair in pending)
                if (pair.Value.Cancellation.IsCancellationRequested || now >= pair.Value.Deadline)
                    expired.Add(pair.Key);

            foreach (int id in expired) RemoveIfExpired(id, pending[id], now);
            expired.Clear();
        }

        /// <summary>모듈 종료와 함께 아직 도착하지 않은 응답의 대기를 끝냅니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (maskedRequests != 0) SetInputMask(false);
            maskedRequests = 0;
            foreach (var waiting in pending.Values) waiting.Completion.TrySetCanceled();
            pending.Clear();
            expired.Clear();
        }

        /// <summary>등록된 패킷 대기 상태에서 취소와 시간 초과를 처리합니다.</summary>
        /// <param name="id">대기 요청의 연결 식별자입니다.</param>
        /// <param name="waiting">이 호출이 보관한 대기 정보입니다.</param>
        /// <param name="now">실시간 기준 현재 시각입니다.</param>
        /// <returns>대기를 종료하고 제거했으면 참입니다.</returns>
        private bool RemoveIfExpired(int id, Pending waiting, double now)
        {
            bool cancelled = waiting.Cancellation.IsCancellationRequested;
            if (!cancelled && now < waiting.Deadline) return false;

            pending.Remove(id);
            ReleaseInputMask(waiting);
            if (cancelled)
                waiting.Completion.TrySetCanceled(waiting.Cancellation);
            else
                waiting.Completion.TrySetException(new TimeoutException($"패킷 응답 대기 시간이 지났습니다. {waiting.PacketId}"));
            return true;
        }

        /// <summary>입력 차단을 요청한 마지막 대기가 끝나면 마스크를 내립니다.</summary>
        /// <param name="waiting">종료된 요청 상태입니다.</param>
        private void ReleaseInputMask(Pending waiting)
        {
            if (!disposed && waiting.BlocksInput && --maskedRequests == 0) SetInputMask(false);
        }

        /// <summary>월드의 입력 처리기와 프로젝트 UI에서 읽을 마스크를 활성 또는 비활성으로 바꿉니다.</summary>
        /// <param name="enabled">게임 입력을 차단할지 지정합니다.</param>
        private void SetInputMask(bool enabled)
        {
            if (!world.IsCreated) return;
            var manager = world.EntityManager;
            if (manager.HasComponent<InputMaskComponent>(inputMask))
                manager.SetComponentEnabled<InputMaskComponent>(inputMask, enabled);
        }

        /// <summary>이 연결에서 사용할 새 요청 식별자와 본문으로 패킷을 구성합니다.</summary>
        /// <param name="packetId">응답이 되돌려 줄 공통 연산 번호입니다.</param>
        /// <param name="payload">패킷 본문입니다.</param>
        /// <returns>요청 종류와 연결 식별자가 설정된 메시지입니다.</returns>
        private NetworkMessageBufferElement MakeRequest(int packetId, FixedList512Bytes<byte> payload) => new()
        {
            Type = packetId,
            Kind = NetworkPacketKind.Request,
            Sequence = checked(++sequence),
            Data = payload
        };

        /// <summary>요청에 정해진 코덱을 적용합니다.</summary>
        /// <param name="message">직렬화할 패킷입니다.</param>
        /// <returns>전송 계층에 넘길 패킷 바이트입니다.</returns>
        private ArraySegment<byte> Encode(in NetworkMessageBufferElement message) =>
            codec.TryEncode(in message, out var frame)
                ? frame
                : throw new InvalidOperationException($"패킷을 인코딩할 수 없습니다. {message.Type}");
    }
}
