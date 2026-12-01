using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using WorkflowKit.Core;
using WorkflowKit.Resources;

namespace WorkflowKit.UI
{
    /// <summary>ECS 화면 상태와 Unity 표시 인스턴스의 수명을 연결합니다.</summary>
    internal sealed class UIViewLifecycle : IDisposable
    {
        private sealed class Screen
        {
            public FixedString64Bytes Key;
            public string ResourceKey;
            public Transform Parent;
            public bool WantsOpen;
            public bool Shown;
            public UIState State;
            public CancellationTokenSource Opening;
            public Task Pending = Task.CompletedTask;
            public UIOpenContext Context;
            public AssetLease<GameObject> Lease;
            public BaseUIView View;
        }

        private readonly ModuleContext context;
        private readonly Dictionary<FixedString64Bytes, Screen> screens = new();
        private readonly HashSet<Screen> leased = new();
        private readonly List<Screen> openOrder = new();
        private readonly List<Screen> removedViews = new();
        private readonly CancellationTokenSource stopping = new();
        private readonly CancellationToken stopToken;
        private GameObject root;
        private bool disposed;
        public FixedString64Bytes Focused => openOrder.Count == 0 ? default : openOrder[^1].Key;

        /// <summary>화면이 속할 ECS 월드와 서비스 문맥을 저장합니다.</summary>
        /// <param name="context">화면 상태와 서비스에 접근할 문맥입니다.</param>
        public UIViewLifecycle(ModuleContext context)
        {
            this.context = context;
            stopToken = stopping.Token;
        }

        /// <summary>표시할 화면을 리소스 풀 키에 연결합니다.</summary>
        /// <param name="key">ECS 요청에 사용할 화면 키입니다.</param>
        /// <param name="resourceKey">리소스 풀에 등록한 프리팹 키입니다.</param>
        /// <param name="parent">프로젝트 UI 표시 부모입니다.</param>
        public void Register(FixedString64Bytes key, string resourceKey, Transform parent)
        {
            if (disposed) throw new ObjectDisposedException(nameof(UIManager));
            if (key.IsEmpty) throw new ArgumentException("화면 키가 필요합니다.", nameof(key));
            if (string.IsNullOrWhiteSpace(resourceKey)) throw new ArgumentException("프리팹 키가 필요합니다.", nameof(resourceKey));
            screens.Add(key, new Screen { Key = key, ResourceKey = resourceKey, Parent = parent });
        }

        /// <summary>닫기가 끝난 화면의 등록을 제거합니다.</summary>
        /// <param name="key">제거할 화면 키입니다.</param>
        /// <returns>등록을 제거했으면 참입니다.</returns>
        public bool Unregister(FixedString64Bytes key)
        {
            if (!screens.TryGetValue(key, out var screen)) return false;
            if (!screen.Pending.IsCompleted || screen.WantsOpen || screen.Lease != null)
                throw new InvalidOperationException($"화면을 닫은 뒤 등록을 해제해 주세요. {key}");
            return screens.Remove(key);
        }

        /// <summary>대여와 준비, 열기 연출을 순서대로 실행합니다.</summary>
        /// <param name="key">열 화면 키입니다.</param>
        /// <param name="dataSource">화면이 참조할 ECS 데이터 엔티티입니다.</param>
        /// <returns>열기 연출이 끝날 때 완료되는 작업입니다.</returns>
        public Task OpenAsync(FixedString64Bytes key, Entity dataSource)
        {
            if (disposed) throw new ObjectDisposedException(nameof(UIManager));
            if (!screens.TryGetValue(key, out var screen))
                throw new KeyNotFoundException($"등록되지 않은 화면입니다. {key}");
            if (screen.WantsOpen) return screen.Pending;
            screen.WantsOpen = true;
            var opening = CancellationTokenSource.CreateLinkedTokenSource(stopToken);
            screen.Opening = opening;
            return Queue(screen, () => OpenCoreAsync(screen, dataSource, opening));
        }

        /// <summary>진행 중인 준비를 취소하거나 열린 화면을 닫습니다.</summary>
        /// <param name="key">닫을 화면 키입니다.</param>
        /// <returns>화면 인스턴스가 반납될 때 완료되는 작업입니다.</returns>
        public Task CloseAsync(FixedString64Bytes key)
        {
            if (!screens.TryGetValue(key, out var screen)) return Task.CompletedTask;
            if (!screen.WantsOpen) return screen.Pending;
            screen.WantsOpen = false;
            var opening = screen.Opening;
            screen.Opening = null;
            var closing = Queue(screen, () => CloseCoreAsync(screen));
            Cancel(opening);
            return closing;
        }

        /// <summary>열기 연출이 완료된 화면에 새 데이터 소스를 전달합니다.</summary>
        /// <param name="key">갱신할 화면 키입니다.</param>
        /// <param name="dataSource">표시에 사용할 ECS 데이터 엔티티입니다.</param>
        public void Refresh(FixedString64Bytes key, Entity dataSource)
        {
            if (!screens.TryGetValue(key, out var screen) || !screen.WantsOpen ||
                screen.State != UIState.Open || screen.View == null) return;
            screen.Context = new UIOpenContext(context.World, key, screen.Context.ViewEntity, dataSource);
            Publish(screen, UIState.Open);
            screen.View.Refresh(screen.Context);
        }

        /// <summary>외부에서 화면 인스턴스나 표시 부모가 제거되면 대여를 정리합니다.</summary>
        public void Tick()
        {
            foreach (var screen in leased)
                if (screen.View == null) removedViews.Add(screen);
            try
            {
                foreach (var screen in removedViews) Apply(new UIRequestBufferElement { View = screen.Key, Operation = UIOperation.Close });
            }
            finally { removedViews.Clear(); }
        }

        /// <summary>ECS 요청 큐에서 비동기 화면 작업을 시작하고 오류를 기록합니다.</summary>
        /// <param name="request">화면 키와 데이터 엔티티, 작업 종류입니다.</param>
        public void Apply(UIRequestBufferElement request) => _ = ApplyAsync(request);

        /// <summary>모든 화면 작업을 취소하고 이 모듈이 소유한 뷰와 표시 루트를 반환합니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Cancel(stopping);
            stopping.Dispose();
            var snapshot = new List<Screen>(screens.Values);
            screens.Clear();
            foreach (var screen in snapshot)
            {
                screen.WantsOpen = false;
                try { Release(screen); }
                catch (Exception error) { Debug.LogException(error); }
            }
            if (root != null) UnityEngine.Object.Destroy(root);
        }

        /// <summary>ECS 요청에 해당하는 공개 수명 작업을 실행합니다.</summary>
        /// <param name="request">화면 키, 작업, 데이터 엔티티입니다.</param>
        /// <returns>요청에 해당하는 수명 작업입니다.</returns>
        private async Task ApplyAsync(UIRequestBufferElement request)
        {
            try
            {
                switch (request.Operation)
                {
                    case UIOperation.Open: await OpenAsync(request.View, request.DataSource); break;
                    case UIOperation.Close: await CloseAsync(request.View); break;
                    case UIOperation.Refresh: Refresh(request.View, request.DataSource); break;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { Debug.LogException(error); }
        }

        /// <summary>한 화면의 수명 작업을 앞선 작업과 겹치지 않게 기록합니다.</summary>
        /// <param name="screen">작업을 소유할 화면입니다.</param>
        /// <param name="run">앞선 작업이 끝난 뒤 실행할 함수입니다.</param>
        /// <returns>새로 등록한 작업의 완료 상태입니다.</returns>
        private static Task Queue(Screen screen, Func<Task> run)
        {
            var previous = screen.Pending;
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            screen.Pending = completion.Task;
            _ = RunAfterAsync(previous, run, completion);
            return completion.Task;
        }

        /// <summary>이전 작업의 성공 여부와 관계없이 다음 수명 작업을 실행합니다.</summary>
        /// <param name="previous">먼저 끝나야 할 작업입니다.</param>
        /// <param name="run">이번에 실행할 수명 작업입니다.</param>
        /// <param name="completion">호출자에게 완료 결과를 전달합니다.</param>
        /// <returns>작업의 결과를 전달하고 끝나는 내부 실행입니다.</returns>
        private static async Task RunAfterAsync(Task previous, Func<Task> run, TaskCompletionSource<bool> completion)
        {
            try { await previous; }
            catch { }

            try
            {
                await run();
                completion.TrySetResult(true);
            }
            catch (OperationCanceledException canceled) { completion.TrySetCanceled(canceled.CancellationToken); }
            catch (Exception error) { completion.TrySetException(error); }
        }

        /// <summary>실제 프리팹을 받은 뒤 비활성 준비, 스크린 표시, 열기 연출을 실행합니다.</summary>
        /// <param name="screen">등록된 화면입니다.</param>
        /// <param name="dataSource">프로젝트 데이터 엔티티입니다.</param>
        /// <param name="opening">이 열기 작업만을 위한 취소 소스입니다.</param>
        /// <returns>화면 열기가 완료되는 작업입니다.</returns>
        private async Task OpenCoreAsync(Screen screen, Entity dataSource, CancellationTokenSource opening)
        {
            var cancellation = opening.Token;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                var entity = context.Entities.Create(typeof(UIStateComponent));
                screen.Context = new UIOpenContext(context.World, screen.Key, entity, dataSource);
                Publish(screen, UIState.Loading);
                var pool = context.Services.Get<ResourcePool>();
                var parent = ReferenceEquals(screen.Parent, null) ? GetRoot() : screen.Parent;
                var lease = await pool.RentAsync(screen.ResourceKey, parent, cancellation);
                if (cancellation.IsCancellationRequested)
                {
                    lease.Dispose();
                    cancellation.ThrowIfCancellationRequested();
                }

                screen.Lease = lease;
                screen.View = lease.Asset.GetComponent<BaseUIView>();
                if (screen.View == null)
                    throw new InvalidOperationException($"프리팹 루트에 BaseUIView 구현이 필요합니다. {screen.ResourceKey}");
                leased.Add(screen);
                Publish(screen, UIState.PreOpen);
                await screen.View.PreOpen(screen.Context, cancellation);
                cancellation.ThrowIfCancellationRequested();

                var view = screen.View;
                if (view == null) throw new OperationCanceledException("준비하던 화면이 제거되었습니다.");
                Publish(screen, UIState.Opening);
                view.transform.SetAsLastSibling();
                cancellation.ThrowIfCancellationRequested();
                screen.Shown = true;
                openOrder.Add(screen);
                view.gameObject.SetActive(true);
                cancellation.ThrowIfCancellationRequested();
                view.Open(screen.Context);
                cancellation.ThrowIfCancellationRequested();
                await view.UIAni(UIAnimationPhase.Open, cancellation);
                cancellation.ThrowIfCancellationRequested();
                if (view == null) throw new OperationCanceledException("열리던 화면이 제거되었습니다.");
                Publish(screen, UIState.Open);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested && screen.Shown && !disposed)
            {
                // 이미 표시한 화면은 대기 중인 닫기 작업에 넘깁니다.
                throw;
            }
            catch
            {
                if (screen.Opening == opening) screen.WantsOpen = false;
                try { Release(screen); }
                catch (Exception cleanupError) { Debug.LogException(cleanupError); }
                throw;
            }
            finally
            {
                if (screen.Opening == opening) screen.Opening = null;
                opening.Dispose();
            }
        }

        /// <summary>열기 요청이 끝난 뒤 닫기 연출과 반납을 처리합니다.</summary>
        /// <param name="screen">반납할 화면입니다.</param>
        /// <returns>화면 반납까지 이어지는 작업입니다.</returns>
        private async Task CloseCoreAsync(Screen screen)
        {
            if (screen.Lease == null) return;
            openOrder.Remove(screen);
            try
            {
                Publish(screen, UIState.Closing);
                var view = screen.View;
                if (!screen.Shown || view == null) return;
                view.PreClose(screen.Context);
                stopToken.ThrowIfCancellationRequested();
                await view.UIAni(UIAnimationPhase.Close, stopToken);
            }
            finally { Release(screen); }
        }

        /// <summary>정리 훅을 호출하고 인스턴스와 ECS 엔티티를 각각 반환합니다.</summary>
        /// <param name="screen">현재 작업이 보유한 화면입니다.</param>
        private void Release(Screen screen)
        {
            var view = screen.View;
            var lease = screen.Lease;
            var lastContext = screen.Context;
            screen.View = null;
            screen.Lease = null;
            screen.Shown = false;
            screen.Context = default;
            openOrder.Remove(screen);
            leased.Remove(screen);
            try
            {
                if (view != null) view.Close(lastContext);
            }
            finally
            {
                try { lease?.Dispose(); }
                finally
                {
                    var entity = lastContext.ViewEntity;
                    if (entity != Entity.Null && context.World.IsCreated && context.World.EntityManager.Exists(entity))
                        context.World.EntityManager.DestroyEntity(entity);
                }
            }
        }

        /// <summary>현재 표시 단계와 데이터를 화면 엔티티에 기록합니다.</summary>
        /// <param name="screen">상태를 기록할 화면입니다.</param>
        /// <param name="state">현재 처리 단계입니다.</param>
        private void Publish(Screen screen, UIState state)
        {
            screen.State = state;
            var entity = screen.Context.ViewEntity;
            if (context.World.IsCreated && context.World.EntityManager.Exists(entity))
                context.World.EntityManager.SetComponentData(entity, new UIStateComponent
                {
                    View = screen.Key,
                    DataSource = screen.Context.DataSource,
                    State = state
                });
        }

        /// <summary>프로젝트 부모를 지정하지 않은 화면을 앱 수명에 배치합니다.</summary>
        /// <returns>첫 사용에 생성되는 기본 표시 부모입니다.</returns>
        private Transform GetRoot()
        {
            if (root != null) return root.transform;
            root = new GameObject("WorkflowKit UI");
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(root);
            return root.transform;
        }

        /// <summary>취소 콜백에서 오류가 나도 수명 정리를 계속할 수 있게 합니다.</summary>
        /// <param name="source">취소할 진행 중 작업의 토큰 소스입니다.</param>
        private static void Cancel(CancellationTokenSource source)
        {
            try { source?.Cancel(); }
            catch (Exception error) { Debug.LogException(error); }
        }
    }
}
