using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WorkflowKit.Resources;

namespace WorkflowKit.Strings
{
    /// <summary>리소스 제공자에서 언어 에셋을 비동기로 읽고 매니저에 반영합니다.</summary>
    public sealed class LanguageAssetLoader : IDisposable
    {
        private readonly ResourceManager resources;
        private readonly LanguageManager language;
        private List<AssetLease<StringLanguageAsset>> active = new();
        private int generation;
        private bool disposed;

        public LanguageAssetLoader(ResourceManager resources, LanguageManager language)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.language = language ?? throw new ArgumentNullException(nameof(language));
        }

        /// <summary>요청한 모든 에셋을 읽은 뒤 한 번에 언어를 교체합니다. 더 최신 요청이 있으면 false를 반환합니다.</summary>
        public async Task<bool> LoadAsync(IReadOnlyList<string> assetKeys, string code, CancellationToken cancellation = default)
        {
            if (disposed) throw new ObjectDisposedException(nameof(LanguageAssetLoader));
            if (assetKeys == null || assetKeys.Count == 0) throw new ArgumentException("언어 에셋 키가 필요합니다.", nameof(assetKeys));
            StringLanguageCode.Normalize(code);
            var unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (var key in assetKeys)
                if (string.IsNullOrWhiteSpace(key) || !unique.Add(key))
                    throw new ArgumentException("언어 에셋 키가 비어 있거나 중복되었습니다.", nameof(assetKeys));
            int request = ++generation;
            var loaded = new List<AssetLease<StringLanguageAsset>>(assetKeys.Count);
            try
            {
                foreach (var key in assetKeys)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (disposed || request != generation) return false;
                    loaded.Add(await resources.AcquireAsync<StringLanguageAsset>(key, cancellation));
                }
                cancellation.ThrowIfCancellationRequested();
                if (disposed || request != generation) return false;
                var assets = new List<StringLanguageAsset>(loaded.Count);
                foreach (var lease in loaded) assets.Add(lease.Asset);
                language.SetLanguage(assets, code);
                if (disposed || request != generation) return false;
                var previous = active;
                active = loaded;
                loaded = null;
                foreach (var lease in previous) lease.Dispose();
                return true;
            }
            finally
            {
                if (loaded != null)
                    foreach (var lease in loaded) lease.Dispose();
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            generation++;
            foreach (var lease in active) lease.Dispose();
            active.Clear();
        }
    }
}
