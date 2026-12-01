using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace WorkflowKit.Resources
{
    /// <summary>메인 스레드에서 키와 타입별 에셋 로딩과 대여를 관리합니다.</summary>
    public sealed class ResourceManager : IDisposable
    {
        private sealed class Entry
        {
            public Task<IDisposable> Loading;
            public int Users;
            public bool Closed;
        }

        private readonly IAssetProvider provider;
        private readonly Dictionary<(Type, string), Entry> entries = new();
        private bool disposed;

        /// <summary>등록한 에셋 제공자를 사용합니다.</summary>
        /// <param name="provider">실제 에셋을 읽을 제공자입니다.</param>
        public ResourceManager(IAssetProvider provider)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        /// <summary>로드를 공유하고 호출 단위의 대여 핸들을 반환합니다.</summary>
        /// <typeparam name="T">가져올 Unity 에셋 타입입니다.</typeparam>
        /// <param name="key">에셋 제공자가 해석할 키입니다.</param>
        /// <param name="cancellation">공유 로딩이 끝났을 때 이 요청에 적용할 취소입니다.</param>
        /// <returns>사용을 마치면 해제할 핸들입니다.</returns>
        public async Task<AssetLease<T>> AcquireAsync<T>(string key, CancellationToken cancellation = default)
            where T : UnityEngine.Object
        {
            if (disposed) throw new ObjectDisposedException(nameof(ResourceManager));
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("에셋 키를 지정합니다.", nameof(key));
            cancellation.ThrowIfCancellationRequested();
            var id = (typeof(T), key);
            if (!entries.TryGetValue(id, out var entry))
            {
                entry = new Entry { Loading = BeginLoad<T>(key) };
                entries.Add(id, entry);
            }

            entry.Users++;
            try
            {
                var shared = (AssetLease<T>)await entry.Loading;
                cancellation.ThrowIfCancellationRequested();
                if (entry.Closed) throw new ObjectDisposedException(nameof(ResourceManager));
                return new AssetLease<T>(shared.Asset, () => Release(id, entry));
            }
            catch
            {
                Release(id, entry);
                throw;
            }
        }

        /// <summary>제공자의 타입별 원본 핸들을 가져옵니다.</summary>
        /// <typeparam name="T">에셋 타입입니다.</typeparam>
        /// <param name="key">로드할 에셋 키입니다.</param>
        /// <returns>관리자가 소유할 원본 핸들입니다.</returns>
        private async Task<IDisposable> BeginLoad<T>(string key) where T : UnityEngine.Object
            => await provider.LoadAsync<T>(key);

        /// <summary>키의 마지막 대여가 끝나면 원본 핸들을 해제합니다.</summary>
        /// <param name="id">타입과 키로 만든 캐시 식별자입니다.</param>
        /// <param name="entry">해제할 대여 기록입니다.</param>
        private void Release((Type, string) id, Entry entry)
        {
            if (entry.Closed || --entry.Users != 0) return;
            entries.Remove(id);
            Close(entry);
        }

        /// <summary>원본 리소스 핸들을 한 번만 해제하도록 예약합니다.</summary>
        /// <param name="entry">종료할 대여 기록입니다.</param>
        private static void Close(Entry entry)
        {
            entry.Closed = true;
            _ = ReleaseWhenReady(entry.Loading);
        }

        /// <summary>로드가 끝난 원본 핸들을 해제합니다.</summary>
        /// <param name="loading">원본 핸들을 반환할 작업입니다.</param>
        /// <returns>해제가 끝나는 작업입니다.</returns>
        private static async Task ReleaseWhenReady(Task<IDisposable> loading)
        {
            IDisposable handle;
            try { handle = await loading; }
            catch { return; }
            try { handle.Dispose(); }
            catch (Exception failure) { Debug.LogException(failure); }
        }

        /// <summary>관리자가 소유한 원본 핸들을 정리합니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var entry in entries.Values) Close(entry);
            entries.Clear();
        }
    }
}
