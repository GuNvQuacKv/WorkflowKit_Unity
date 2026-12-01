using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace WorkflowKit.Resources
{
    public sealed class AssetLease<T> : IDisposable where T : UnityEngine.Object
    {
        private Action release;
        public T Asset { get; }
        public bool IsDisposed => release == null;

        /// <summary>에셋과 한 번 실행할 해제 콜백을 담습니다.</summary>
        /// <param name="asset">사용할 에셋입니다.</param>
        /// <param name="release">대여를 종료할 때 실행할 함수입니다.</param>
        public AssetLease(T asset, Action release)
        {
            Asset = asset != null ? asset : throw new ArgumentNullException(nameof(asset));
            this.release = release ?? throw new ArgumentNullException(nameof(release));
        }

        /// <summary>대여 핸들이 가진 해제 함수를 한 번 호출합니다.</summary>
        public void Dispose() => Interlocked.Exchange(ref release, null)?.Invoke();
    }

    public interface IAssetProvider
    {
        /// <summary>키에 해당하는 타입의 에셋을 로드합니다.</summary>
        /// <typeparam name="T">읽을 Unity 에셋 타입입니다.</typeparam>
        /// <param name="key">제공자의 리소스 키입니다.</param>
        /// <param name="cancellation">로드 취소 요청입니다.</param>
        /// <returns>제공자의 에셋 대여 핸들입니다.</returns>
        Task<AssetLease<T>> LoadAsync<T>(string key, CancellationToken cancellation = default)
            where T : UnityEngine.Object;
    }

    public sealed class ResourcesAssetProvider : IAssetProvider
    {
        /// <summary>Unity Resources에서 에셋을 비동기로 가져옵니다.</summary>
        /// <typeparam name="T">로드할 Unity 에셋 타입입니다.</typeparam>
        /// <param name="key">Resources 폴더 기준 상대 키입니다.</param>
        /// <param name="cancellation">결과 수신에 대한 취소 요청입니다.</param>
        /// <returns>가져온 에셋의 사용 핸들입니다.</returns>
        public async Task<AssetLease<T>> LoadAsync<T>(string key, CancellationToken cancellation = default)
            where T : UnityEngine.Object
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("리소스 키를 지정합니다.", nameof(key));
            cancellation.ThrowIfCancellationRequested();
            ResourceRequest request = UnityEngine.Resources.LoadAsync<T>(key);
            while (!request.isDone) await Task.Yield();
            cancellation.ThrowIfCancellationRequested();
            if (!(request.asset is T asset)) throw new InvalidOperationException($"리소스를 찾을 수 없습니다. {key}");
            return new AssetLease<T>(asset, () => { });
        }
    }
}
