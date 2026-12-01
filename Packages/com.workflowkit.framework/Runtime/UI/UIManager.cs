using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace WorkflowKit.UI
{
    public enum UIOperation { Open, Close, Refresh }

    public struct UIRequestBufferElement : IBufferElementData
    {
        public UIOperation Operation;
        public FixedString64Bytes View;
        public Entity DataSource;
    }

    public interface IUIBackend
    {
        /// <summary>데이터 소스와 화면을 연결합니다.</summary>
        /// <param name="request">열 화면의 키와 데이터 엔티티입니다.</param>
        void Open(in UIRequestBufferElement request);

        /// <summary>화면의 연결을 해제하고 표시 자원을 반환합니다.</summary>
        /// <param name="view">닫을 화면 키입니다.</param>
        void Close(FixedString64Bytes view);

        /// <summary>현재 화면의 데이터 표시를 갱신합니다.</summary>
        /// <param name="request">갱신할 화면과 데이터 엔티티입니다.</param>
        void Refresh(in UIRequestBufferElement request);
    }

    /// <summary>월드의 화면 열기, 닫기, 갱신 및 최상단 화면을 관리합니다.</summary>
    public sealed class UIManager : IDisposable
    {
        private readonly IUIBackend backend;
        private readonly UIViewLifecycle lifecycle;
        private readonly List<FixedString64Bytes> opened = new();
        private bool disposed;
        public FixedString64Bytes Focused => lifecycle != null ? lifecycle.Focused : opened.Count == 0 ? default : opened[^1];

        /// <summary>프로젝트의 화면 표시기를 연결합니다.</summary>
        /// <param name="backend">화면 수명과 표시를 실행할 어댑터입니다.</param>
        public UIManager(IUIBackend backend)
        {
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
        }

        /// <summary>필요할 때 프리팹을 대여하는 표시 수명을 연결합니다.</summary>
        /// <param name="lifecycle">이 ECS 월드의 뷰 수명 관리자입니다.</param>
        internal UIManager(UIViewLifecycle lifecycle) => this.lifecycle = lifecycle;

        /// <summary>화면 키와 리소스 풀의 프리팹 키를 등록합니다.</summary>
        /// <param name="view">ECS 요청에 사용할 고유 화면 키입니다.</param>
        /// <param name="resourceKey">ResourcePool에 등록한 프리팹 키입니다.</param>
        /// <param name="parent">UI가 표시될 부모입니다. 비우면 앱 수명의 표시 루트를 사용합니다.</param>
        public void RegisterView(FixedString64Bytes view, string resourceKey, Transform parent = null)
            => GetLifecycle().Register(view, resourceKey, parent);

        /// <summary>닫힌 화면의 등록을 제거합니다.</summary>
        /// <param name="view">제거할 화면 키입니다.</param>
        /// <returns>등록을 찾아 제거했으면 참입니다.</returns>
        public bool UnregisterView(FixedString64Bytes view) => GetLifecycle().Unregister(view);

        /// <summary>화면의 준비, 활성화 및 열기 연출이 끝나는 시점을 기다립니다.</summary>
        /// <param name="view">열 화면 키입니다.</param>
        /// <param name="dataSource">화면이 참조할 ECS 엔티티입니다. 생략하면 Entity.Null을 사용합니다.</param>
        /// <returns>화면 열기가 끝나는 작업입니다. 이미 열려 있거나 열리는 중이면 같은 요청을 공유합니다.</returns>
        public Task OpenAsync(FixedString64Bytes view, Entity dataSource = default)
        {
            if (lifecycle != null) return lifecycle.OpenAsync(view, dataSource);
            Apply(new UIRequestBufferElement { Operation = UIOperation.Open, View = view, DataSource = dataSource });
            return Task.CompletedTask;
        }

        /// <summary>지정 화면을 닫고 인스턴스 반납을 기다립니다.</summary>
        /// <param name="view">닫을 화면 키입니다.</param>
        /// <returns>닫기 및 반납이 끝나는 작업입니다.</returns>
        public Task CloseAsync(FixedString64Bytes view)
        {
            if (lifecycle != null) return lifecycle.CloseAsync(view);
            Apply(new UIRequestBufferElement { Operation = UIOperation.Close, View = view });
            return Task.CompletedTask;
        }

        /// <summary>열린 화면의 표시를 새 데이터로 갱신합니다.</summary>
        /// <param name="view">갱신할 화면 키입니다.</param>
        /// <param name="dataSource">새 데이터 엔티티입니다.</param>
        public void Refresh(FixedString64Bytes view, Entity dataSource = default)
        {
            if (lifecycle != null) lifecycle.Refresh(view, dataSource);
            else Apply(new UIRequestBufferElement { Operation = UIOperation.Refresh, View = view, DataSource = dataSource });
        }

        /// <summary>이니셜라이저가 선택한 동적 화면 수명을 확인합니다.</summary>
        /// <returns>화면 프리팹 등록을 지원하는 수명 구현입니다.</returns>
        private UIViewLifecycle GetLifecycle() => lifecycle ??
            throw new InvalidOperationException("프리팹 등록에는 기본 UIModule을 사용합니다.");

        /// <summary>열기, 닫기, 갱신 요청을 처리하고 현재 화면 순서를 갱신합니다.</summary>
        /// <param name="request">화면 키와 실행할 작업입니다.</param>
        public void Apply(UIRequestBufferElement request)
        {
            if (disposed || request.View.IsEmpty) return;
            if (lifecycle != null)
            {
                lifecycle.Apply(request);
                return;
            }

            int index = opened.IndexOf(request.View);
            switch (request.Operation)
            {
                case UIOperation.Open when index < 0:
                    backend.Open(in request);
                    opened.Add(request.View);
                    break;
                case UIOperation.Refresh when index >= 0:
                    backend.Refresh(in request);
                    break;
                case UIOperation.Close when index >= 0:
                    backend.Close(request.View);
                    opened.RemoveAt(index);
                    break;
            }
        }

        /// <summary>현재 열린 화면을 최신 화면부터 닫습니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (lifecycle != null)
            {
                lifecycle.Dispose();
                return;
            }

            var failures = new List<Exception>();
            for (int i = opened.Count - 1; i >= 0; i--)
            {
                try { backend.Close(opened[i]); }
                catch (Exception error) { failures.Add(error); }
            }

            opened.Clear();
            if (failures.Count != 0) throw new AggregateException(failures);
        }
    }
}
