using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Entities;
using UnityEngine;
using WorkflowKit.Core;

namespace WorkflowKit.Network
{
    /// <summary>요청마다 ECS 엔티티를 만들고 수신 단계에서 프로젝트 결과 반영을 실행합니다.</summary>
    public sealed class NetworkRequestManager : IDisposable
    {
        private sealed class PendingRequest
        {
            public CancellationTokenSource Cancellation;
            public Task Work;
            public Func<NetworkRequestStatus> ReadStatus;
            public Action Deliver;
        }

        private readonly ModuleContext context;
        private readonly NetworkRequestClient client;
        private readonly Dictionary<Entity, PendingRequest> pending = new();
        private readonly List<Entity> finished = new();
        private bool disposed;

        /// <summary>공통 요청 클라이언트와 ECS 수신 단계를 연결합니다.</summary>
        /// <param name="context">요청 엔티티를 생성하는 등록 범위입니다.</param>
        /// <param name="client">Local 또는 원격 서버에 접속할 클라이언트입니다.</param>
        internal NetworkRequestManager(ModuleContext context, NetworkRequestClient client)
        {
            this.context = context;
            this.client = client;
        }

        /// <summary>서버 연산을 시작하고 응답 상태를 조회할 ECS 엔티티를 반환합니다.</summary>
        /// <typeparam name="TRequest">연산의 요청 타입입니다.</typeparam>
        /// <typeparam name="TResponse">서버가 확정한 결과 타입입니다.</typeparam>
        /// <param name="operation">공통 연산 계약입니다.</param>
        /// <param name="request">연산에 전달할 입력입니다.</param>
        /// <param name="onResponse">수신 단계에서 성공이나 게임 규칙 거절을 적용할 함수입니다.</param>
        /// <param name="cancellation">요청 대기를 취소할 토큰입니다.</param>
        /// <returns>처리 후 Release로 반환할 ECS 요청 엔티티입니다.</returns>
        public Entity Submit<TRequest, TResponse>(NetworkOperation<TRequest, TResponse> operation, TRequest request,
            Action<Entity, NetworkResponse<TResponse>> onResponse = null, CancellationToken cancellation = default)
        {
            if (disposed) throw new ObjectDisposedException(nameof(NetworkRequestManager));
            var entity = context.Entities.Create(typeof(NetworkRequestComponent));
            var manager = context.World.EntityManager;
            manager.SetComponentData(entity, new NetworkRequestComponent { Environment = client.Environment, Owner = context.Entities.Owner });
            var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            var work = client.SendAsync(operation, request, requestCancellation.Token);
            var pendingRequest = new PendingRequest
            {
                Cancellation = requestCancellation,
                Work = work,
                ReadStatus = () => work.Result.Status == NetworkResponseStatus.Succeeded
                    ? NetworkRequestStatus.Succeeded
                    : NetworkRequestStatus.Rejected,
                Deliver = () => onResponse?.Invoke(entity, work.Result)
            };
            if (!disposed)
            {
                pending.Add(entity, pendingRequest);
                return entity;
            }
            Cancel(pendingRequest);
            throw new ObjectDisposedException(nameof(NetworkRequestManager));
        }

        /// <summary>요청 엔티티를 반환합니다. 대기 중이면 클라이언트의 대기를 취소합니다.</summary>
        /// <param name="entity">Submit에서 반환한 요청 엔티티입니다.</param>
        /// <returns>소유 중인 요청 엔티티를 반환했으면 참입니다.</returns>
        public bool Release(Entity entity)
        {
            if (disposed || !context.World.IsCreated) return false;
            var manager = context.World.EntityManager;
            if (!manager.HasComponent<NetworkRequestComponent>(entity)) return false;
            if (manager.GetComponentData<NetworkRequestComponent>(entity).Owner != context.Entities.Owner) return false;
            manager.DestroyEntity(entity);
            if (pending.Remove(entity, out var request)) Cancel(request);
            return true;
        }

        /// <summary>완료한 응답을 ECS 수신 단계에서 반영하고 소멸한 요청의 대기를 취소합니다.</summary>
        internal void Receive()
        {
            if (disposed) return;
            var manager = context.World.EntityManager;
            foreach (var pair in pending)
                if (pair.Value.Work.IsCompleted || !manager.HasComponent<NetworkRequestComponent>(pair.Key))
                    finished.Add(pair.Key);

            try
            {
                foreach (var entity in finished)
                {
                    if (!pending.Remove(entity, out var request)) continue;
                    if (!manager.HasComponent<NetworkRequestComponent>(entity))
                    {
                        Cancel(request);
                        continue;
                    }
                    Complete(entity, request, manager);
                }
            }
            finally { finished.Clear(); }
        }

        /// <summary>진행 중인 요청을 취소합니다. 엔티티는 등록 범위의 수명에 따라 해제됩니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            var snapshot = new List<PendingRequest>(pending.Values);
            pending.Clear();
            foreach (var request in snapshot) Cancel(request);
        }

        /// <summary>전송과 게임 결과를 ECS에 쓰고 성공 또는 거절 응답을 전달합니다.</summary>
        /// <param name="entity">응답 상태를 기록할 엔티티입니다.</param>
        /// <param name="request">반영할 완료 요청입니다.</param>
        /// <param name="manager">요청 엔티티의 월드 매니저입니다.</param>
        private void Complete(Entity entity, PendingRequest request, EntityManager manager)
        {
            request.Cancellation.Dispose();
            var result = manager.GetComponentData<NetworkRequestComponent>(entity);
            if (request.Work.IsCanceled) result.Status = NetworkRequestStatus.Cancelled;
            else if (request.Work.IsFaulted)
            {
                result.Status = NetworkRequestStatus.Failed;
                var cause = request.Work.Exception?.GetBaseException();
                if (cause is NetworkTransportException transportError) result.HttpStatusCode = transportError.StatusCode;
            }
            else result.Status = request.ReadStatus();

            manager.SetComponentData(entity, result);
            if (result.Status == NetworkRequestStatus.Succeeded || result.Status == NetworkRequestStatus.Rejected)
            {
                try { request.Deliver(); }
                catch (Exception error) { Debug.LogException(error); }
            }
        }

        /// <summary>요청 결과 대기를 취소하고 이미 실행 중인 작업을 정리합니다.</summary>
        /// <param name="request">취소할 요청입니다.</param>
        private static void Cancel(PendingRequest request)
        {
            try { request.Cancellation.Cancel(); }
            catch (Exception error) { Debug.LogException(error); }
            _ = DisposeWhenReadyAsync(request);
        }

        /// <summary>완료 결과를 관찰한 뒤 요청의 취소 자원을 닫습니다.</summary>
        /// <param name="request">이미 수신 목록에서 제거한 요청입니다.</param>
        /// <returns>취소 자원 정리가 끝나는 작업입니다.</returns>
        private static async Task DisposeWhenReadyAsync(PendingRequest request)
        {
            try { await request.Work; }
            catch { }
            finally { request.Cancellation.Dispose(); }
        }
    }
}
