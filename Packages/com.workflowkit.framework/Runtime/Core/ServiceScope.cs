using System;
using System.Collections.Generic;

namespace WorkflowKit.Core
{
    /// <summary>등록된 서비스와 해제 순서를 관리합니다.</summary>
    public sealed class ServiceScope : IDisposable
    {
        private readonly Dictionary<Type, object> services = new Dictionary<Type, object>();
        private readonly List<IDisposable> owned = new List<IDisposable>();
        private readonly ServiceScope parent;
        private bool disposing;
        private bool disposed;

        /// <summary>독립적인 공통 서비스 범위를 생성합니다.</summary>
        public ServiceScope() { }

        /// <summary>상위 서비스도 조회할 수 있는 범위를 생성합니다.</summary>
        /// <param name="parent">서비스를 빌려 쓸 상위 범위입니다.</param>
        internal ServiceScope(ServiceScope parent) => this.parent = parent;

        /// <summary>지정한 타입으로 서비스를 등록합니다.</summary>
        /// <typeparam name="T">서비스 등록 타입입니다.</typeparam>
        /// <param name="service">등록할 서비스입니다.</param>
        /// <param name="ownsLifetime">종료 시 함께 해제할지 지정합니다.</param>
        public void Register<T>(T service, bool ownsLifetime = false) where T : class
        {
            if (disposing || disposed) throw new ObjectDisposedException(nameof(ServiceScope));
            if (service == null) throw new ArgumentNullException(nameof(service));
            if (services.ContainsKey(typeof(T)))
                throw new InvalidOperationException($"Service already registered: {typeof(T).FullName}");
            services.Add(typeof(T), service);
            if (ownsLifetime && service is IDisposable disposable && !owned.Contains(disposable))
                owned.Add(disposable);
        }

        /// <summary>등록한 서비스를 조회합니다.</summary>
        /// <typeparam name="T">조회할 서비스 타입입니다.</typeparam>
        /// <returns>등록된 서비스입니다.</returns>
        public T Get<T>() where T : class
        {
            if (disposed) throw new ObjectDisposedException(nameof(ServiceScope));
            return TryGet<T>(out var service) ? service :
                throw new InvalidOperationException($"Service missing: {typeof(T).FullName}");
        }

        /// <summary>서비스의 등록 여부를 확인합니다.</summary>
        /// <typeparam name="T">조회할 서비스 타입입니다.</typeparam>
        /// <param name="service">성공 시 조회한 서비스입니다.</param>
        /// <returns>서비스가 등록되어 있으면 참입니다.</returns>
        public bool TryGet<T>(out T service) where T : class
        {
            service = null;
            if (disposed) return false;
            if (services.TryGetValue(typeof(T), out var value))
            {
                service = (T)value;
                return true;
            }
            return parent != null && parent.TryGet(out service);
        }

        /// <summary>소유 서비스를 역순으로 해제합니다.</summary>
        public void Dispose()
        {
            if (disposing || disposed) return;
            disposing = true;
            var failures = new List<Exception>();
            for (int i = owned.Count - 1; i >= 0; --i)
                try { owned[i].Dispose(); } catch (Exception ex) { failures.Add(ex); }
            owned.Clear();
            services.Clear();
            disposed = true;
            disposing = false;
            if (failures.Count > 0) throw new AggregateException(failures);
        }
    }
}
