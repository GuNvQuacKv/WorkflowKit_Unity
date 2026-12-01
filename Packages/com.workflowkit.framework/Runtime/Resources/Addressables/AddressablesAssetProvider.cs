using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Object = UnityEngine.Object;

namespace WorkflowKit.Resources
{
    /// <summary>Unity Addressables의 원본 에셋과 인스턴스를 각각의 대여 핸들로 반환합니다.</summary>
    public sealed class AddressablesAssetProvider : IAssetProvider, IAssetInstanceProvider
    {
        /// <summary>Addressables 주소에서 원본 에셋을 비동기로 읽습니다.</summary>
        /// <typeparam name="T">지정 주소에 등록된 Unity 에셋 타입입니다.</typeparam>
        /// <param name="key">Addressables의 주소입니다.</param>
        /// <param name="cancellation">로드 결과를 받을 때 적용할 취소입니다.</param>
        /// <returns>Addressables 에셋 핸들을 소유하는 대여입니다.</returns>
        public async Task<AssetLease<T>> LoadAsync<T>(string key, CancellationToken cancellation = default) where T : Object
        {
            cancellation.ThrowIfCancellationRequested();
            var handle = Addressables.LoadAssetAsync<T>(key);
            try
            {
                var asset = await ReadResultAsync(handle, key);
                cancellation.ThrowIfCancellationRequested();
                return new AssetLease<T>(asset, () => Addressables.Release(handle));
            }
            catch
            {
                Addressables.Release(handle);
                throw;
            }
        }

        /// <summary>지정한 비활성 부모 아래에 Addressables 프리팹 인스턴스를 생성합니다.</summary>
        /// <param name="address">등록된 프리팹의 주소입니다.</param>
        /// <param name="storage">인스턴스를 비활성 상태로 보관할 부모입니다.</param>
        /// <returns>반납하면 Addressables가 인스턴스를 정리하는 핸들입니다.</returns>
        public async Task<AssetLease<GameObject>> CreateAsync(string address, Transform storage)
        {
            var handle = Addressables.InstantiateAsync(address, storage, trackHandle: false);
            try
            {
                var instance = await ReadResultAsync(handle, address);
                return new AssetLease<GameObject>(instance, () => Addressables.ReleaseInstance(handle));
            }
            catch
            {
                Addressables.Release(handle);
                throw;
            }
        }

        /// <summary>Addressables 작업의 완료를 기다리고 성공한 결과를 확인합니다.</summary>
        /// <typeparam name="T">로드하거나 생성할 Unity 오브젝트 타입입니다.</typeparam>
        /// <param name="handle">Addressables 작업 핸들입니다.</param>
        /// <param name="address">오류를 확인할 주소입니다.</param>
        /// <returns>유효한 작업 결과입니다.</returns>
        private static async Task<T> ReadResultAsync<T>(AsyncOperationHandle<T> handle, string address) where T : Object
        {
            if (!handle.IsDone)
            {
                var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                handle.Completed += _ => completion.TrySetResult(true);
                await completion.Task;
            }
            return handle.Status == AsyncOperationStatus.Succeeded && handle.Result != null
                ? handle.Result
                : throw new InvalidOperationException($"Addressables 작업에 실패했습니다. {address}", handle.OperationException);
        }
    }
}
