using System;
using System.Collections.Generic;
using UnityEngine;

namespace WorkflowKit.Pooling
{
    public interface IPoolItem
    {
        /// <summary>오브젝트를 다시 사용할 때 상태를 초기화합니다.</summary>
        void OnRent();

        /// <summary>오브젝트 반납 전에 프로젝트 상태를 정리합니다.</summary>
        void OnReturn();
    }

    /// <summary>프리팹의 컴포넌트 인스턴스와 대여 상태를 관리합니다.</summary>
    public sealed class ComponentPool<T> : IDisposable where T : Component
    {
        private readonly T prefab;
        private readonly Transform root;
        private readonly int capacity;
        private readonly Queue<T> available = new Queue<T>();
        private readonly HashSet<T> rented = new HashSet<T>();
        private bool disposed;
        public int ActiveCount => rented.Count;
        public int AvailableCount => available.Count;

        /// <summary>프리팹별 컴포넌트 풀을 생성합니다.</summary>
        /// <param name="prefab">생성할 원본 프리팹입니다.</param>
        /// <param name="root">비활성 뷰를 보관할 부모입니다.</param>
        /// <param name="capacity">총 인스턴스 한도이며 0이면 제한을 두지 않습니다.</param>
        public ComponentPool(T prefab, Transform root, int capacity = 0)
        {
            this.prefab = prefab != null ? prefab : throw new ArgumentNullException(nameof(prefab));
            this.root = root;
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            this.capacity = capacity;
        }

        /// <summary>프리팹의 인스턴스를 대여합니다.</summary>
        /// <param name="parent">대여할 인스턴스의 부모입니다.</param>
        /// <returns>대여한 컴포넌트이며 용량을 초과하면 null입니다.</returns>
        public T Rent(Transform parent = null)
        {
            if (disposed) throw new ObjectDisposedException(nameof(ComponentPool<T>));
            rented.RemoveWhere(item => item == null);
            T item = null;
            while (available.Count > 0 && item == null) item = available.Dequeue();
            if (item == null)
            {
                if (capacity > 0 && rented.Count >= capacity) return null;
                item = UnityEngine.Object.Instantiate(prefab, root);
            }
            ResetTransform(item.transform, parent != null ? parent : root);
            rented.Add(item);
            item.gameObject.SetActive(true);
            try { Notify(item, true); }
            catch { rented.Remove(item); Destroy(item); throw; }
            return item;
        }

        /// <summary>인스턴스를 풀에 반환합니다.</summary>
        /// <param name="item">반환할 컴포넌트입니다.</param>
        /// <returns>대여 기록을 반환했으면 참입니다.</returns>
        public bool Return(T item)
        {
            if (disposed) throw new ObjectDisposedException(nameof(ComponentPool<T>));
            if (ReferenceEquals(item, null) || !rented.Remove(item)) return false;
            if (item == null) return true;
            try { Notify(item, false); }
            catch { Destroy(item); throw; }
            ResetTransform(item.transform, root);
            item.gameObject.SetActive(false);
            available.Enqueue(item);
            return true;
        }

        /// <summary>필요한 개수의 인스턴스를 미리 준비합니다.</summary>
        /// <param name="count">확보할 전체 인스턴스 수입니다.</param>
        public void Prewarm(int count)
        {
            if (disposed) throw new ObjectDisposedException(nameof(ComponentPool<T>));
            if (count < 0 || (capacity > 0 && count > capacity))
                throw new ArgumentOutOfRangeException(nameof(count));
            int existing = rented.Count + available.Count;
            for (int i = existing; i < count; ++i)
            {
                T item = UnityEngine.Object.Instantiate(prefab, root);
                item.gameObject.SetActive(false);
                available.Enqueue(item);
            }
        }

        /// <summary>부모와 로컬 변환 초기값을 적용합니다.</summary>
        /// <param name="transform">갱신할 변환입니다.</param>
        /// <param name="parent">설정할 부모입니다.</param>
        private static void ResetTransform(Transform transform, Transform parent)
        {
            transform.SetParent(parent, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }
        /// <summary>컴포넌트의 대여 또는 반환 훅을 호출합니다.</summary>
        /// <param name="item">훅이 있는 인스턴스입니다.</param>
        /// <param name="onRent">대여 훅을 실행할지 지정합니다.</param>
        private static void Notify(T item, bool onRent)
        {
            foreach (var component in item.GetComponents<MonoBehaviour>())
                if (component is IPoolItem hook) { if (onRent) hook.OnRent(); else hook.OnReturn(); }
        }
        /// <summary>풀에서 소유한 오브젝트를 제거합니다.</summary>
        /// <param name="item">제거할 인스턴스입니다.</param>
        private static void Destroy(T item)
        {
            if (item == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(item.gameObject);
            else UnityEngine.Object.DestroyImmediate(item.gameObject);
        }
        /// <summary>대여 인스턴스와 비활성 인스턴스를 모두 제거합니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (T item in rented) Destroy(item);
            while (available.Count > 0) Destroy(available.Dequeue());
            rented.Clear();
        }
    }
}
