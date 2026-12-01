using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace WorkflowKit.Resources
{
    /// <summary>비활성 상태의 프리팹 인스턴스와 그 인스턴스 전용 해제 핸들을 제공합니다.</summary>
    public interface IAssetInstanceProvider
    {
        /// <summary>인스턴스를 비활성 부모 아래에 준비합니다.</summary>
        /// <param name="address">제공자에서 해석하는 프리팹 주소입니다.</param>
        /// <param name="storage">대여 전까지 인스턴스를 숨겨 둘 부모입니다.</param>
        /// <returns>인스턴스와 관련 리소스를 반환할 핸들입니다.</returns>
        Task<AssetLease<GameObject>> CreateAsync(string address, Transform storage);
    }

    /// <summary>메인 스레드에서 리소스의 등록, 대여, 반납과 등록 해제를 관리합니다.</summary>
    public sealed class ResourcePool : IDisposable
    {
        private sealed class Entry
        {
            public string Address;
            public int MaxInactive;
            public bool Registered = true;
            public readonly Stack<AssetLease<GameObject>> Idle = new();
        }

        private readonly ResourceManager assets;
        private readonly IAssetInstanceProvider instances;
        private readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
        private GameObject storage;
        private int pendingCreations;
        private bool disposed;

        /// <summary>원본 에셋 관리자와 프리팹 인스턴스 제공자를 연결합니다.</summary>
        /// <param name="assets">같은 타입과 주소의 에셋을 공유하는 관리자입니다.</param>
        /// <param name="instances">인스턴스를 만들고 해제할 제공자입니다. 원본 에셋만 쓰려면 생략합니다.</param>
        public ResourcePool(ResourceManager assets, IAssetInstanceProvider instances = null)
        {
            this.assets = assets ?? throw new ArgumentNullException(nameof(assets));
            this.instances = instances;
        }

        /// <summary>논리 키와 주소를 등록합니다. 로드와 생성은 대여 시점에 시작합니다.</summary>
        /// <param name="key">호출자가 사용할 고유 키입니다.</param>
        /// <param name="address">Addressables 등 에셋 제공자의 실제 주소입니다.</param>
        /// <param name="maxInactive">반납 후 보관할 인스턴스의 최대 개수입니다. 기본값 0은 즉시 해제합니다.</param>
        public void Register(string key, string address, int maxInactive = 0)
        {
            if (disposed) throw new ObjectDisposedException(nameof(ResourcePool));
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("리소스 키가 필요합니다.", nameof(key));
            if (string.IsNullOrWhiteSpace(address)) throw new ArgumentException("리소스 주소가 필요합니다.", nameof(address));
            if (maxInactive < 0) throw new ArgumentOutOfRangeException(nameof(maxInactive));
            entries.Add(key, new Entry { Address = address, MaxInactive = maxInactive });
        }

        /// <summary>등록된 주소의 원본 에셋을 대여합니다.</summary>
        /// <typeparam name="T">원본 에셋의 Unity 타입입니다.</typeparam>
        /// <param name="key">등록한 리소스 키입니다.</param>
        /// <param name="cancellation">이 대여의 취소 요청입니다.</param>
        /// <returns>사용 후 Dispose로 반납할 핸들입니다.</returns>
        public Task<AssetLease<T>> AcquireAsync<T>(string key, CancellationToken cancellation = default) where T : Object
            => assets.AcquireAsync<T>(GetEntry(key).Address, cancellation);

        /// <summary>인스턴스를 비활성 상태로 대여합니다. 호출자가 초기화한 뒤 직접 활성화합니다.</summary>
        /// <param name="key">등록한 프리팹의 논리 키입니다.</param>
        /// <param name="parent">표시할 부모입니다. 생략하면 활성 씬의 루트에 배치합니다.</param>
        /// <param name="cancellation">대여 취소입니다. 이미 시작한 생성이 완료되면 결과를 바로 반환합니다.</param>
        /// <returns>Dispose로 반납할 인스턴스 핸들입니다.</returns>
        public async Task<AssetLease<GameObject>> RentAsync(string key, Transform parent = null,
            CancellationToken cancellation = default)
        {
            var entry = GetEntry(key);
            if (instances == null) throw new InvalidOperationException("프리팹 인스턴스 제공자를 등록해 주세요.");
            cancellation.ThrowIfCancellationRequested();
            AssetLease<GameObject> instanceLease = null;

            try
            {
                while (entry.Idle.TryPop(out instanceLease) && instanceLease.Asset == null)
                    instanceLease.Dispose();

                if (instanceLease == null)
                {
                    pendingCreations++;
                    try { instanceLease = await instances.CreateAsync(entry.Address, GetStorage()); }
                    finally { pendingCreations--; }
                }

                cancellation.ThrowIfCancellationRequested();
                if (disposed || !entry.Registered)
                    throw new InvalidOperationException($"대여 중 리소스 등록이 해제되었습니다. {key}");
                if (!ReferenceEquals(parent, null) && parent == null)
                    throw new InvalidOperationException($"대여 중 표시할 부모가 제거되었습니다. {key}");

                var instance = instanceLease.Asset;
                instance.SetActive(false);
                instance.transform.SetParent(parent, false);
                if (parent == null && Application.isPlaying)
                    SceneManager.MoveGameObjectToScene(instance, SceneManager.GetActiveScene());

                var rented = instanceLease;
                var lease = new AssetLease<GameObject>(instance, () => Return(entry, rented));
                instanceLease = null;
                return lease;
            }
            finally
            {
                try { instanceLease?.Dispose(); }
                finally { DestroyStorageIfFinished(); }
            }
        }

        /// <summary>등록을 제거하고 대기 인스턴스를 해제합니다. 대여 중인 인스턴스는 반납할 때 해제합니다.</summary>
        /// <param name="key">제거할 리소스 키입니다.</param>
        /// <returns>등록을 찾아 제거했으면 참입니다.</returns>
        public bool Unregister(string key)
        {
            if (!entries.Remove(key, out var entry)) return false;
            entry.Registered = false;
            ReleaseIdle(entry);
            return true;
        }

        /// <summary>등록을 닫고 반납되어 있는 인스턴스와 보관 공간을 정리합니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            var snapshot = new List<Entry>(entries.Values);
            entries.Clear();
            foreach (var entry in snapshot) entry.Registered = false;
            foreach (var entry in snapshot) ReleaseIdle(entry);
            DestroyStorageIfFinished();
        }

        /// <summary>아직 대여할 수 있는 등록을 확인합니다.</summary>
        /// <param name="key">등록을 찾을 논리 키입니다.</param>
        /// <returns>현재 대여 등록입니다.</returns>
        private Entry GetEntry(string key)
        {
            if (disposed) throw new ObjectDisposedException(nameof(ResourcePool));
            if (!entries.TryGetValue(key, out var entry))
                throw new KeyNotFoundException($"등록되지 않은 리소스입니다. {key}");
            return entry;
        }

        /// <summary>인스턴스를 비활성화한 뒤 보관하거나 제공자에 반환합니다.</summary>
        /// <param name="entry">대여 당시의 등록입니다.</param>
        /// <param name="lease">인스턴스 제공자의 원본 핸들입니다.</param>
        private void Return(Entry entry, AssetLease<GameObject> lease)
        {
            var instance = lease.Asset;
            try
            {
                if (instance != null) instance.SetActive(false);
                if (instance != null && entry.Registered && entry.Idle.Count < entry.MaxInactive)
                {
                    instance.transform.SetParent(GetStorage(), false);
                    if (instance != null && entry.Registered && entry.Idle.Count < entry.MaxInactive)
                    {
                        entry.Idle.Push(lease);
                        return;
                    }
                }
            }
            catch
            {
                lease.Dispose();
                throw;
            }
            lease.Dispose();
        }

        /// <summary>이 등록에 반납된 인스턴스를 정리합니다.</summary>
        /// <param name="entry">정리할 등록입니다.</param>
        private static void ReleaseIdle(Entry entry)
        {
            while (entry.Idle.TryPop(out var lease))
            {
                try { lease.Dispose(); }
                catch (Exception error) { Debug.LogException(error); }
            }
        }

        /// <summary>처음 필요해진 시점에 비활성 인스턴스 보관 공간을 만듭니다.</summary>
        /// <returns>이 풀이 소유하는 보관 부모입니다.</returns>
        private Transform GetStorage()
        {
            if (storage != null) return storage.transform;
            storage = new GameObject("WorkflowKit Resource Pool");
            storage.SetActive(false);
            if (Application.isPlaying) Object.DontDestroyOnLoad(storage);
            return storage.transform;
        }

        /// <summary>진행 중인 프리팹 생성이 끝나면 닫힌 풀의 보관 공간을 제거합니다.</summary>
        private void DestroyStorageIfFinished()
        {
            if (!disposed || pendingCreations != 0 || storage == null) return;
            if (Application.isPlaying) Object.Destroy(storage);
            else Object.DestroyImmediate(storage);
            storage = null;
        }
    }
}
