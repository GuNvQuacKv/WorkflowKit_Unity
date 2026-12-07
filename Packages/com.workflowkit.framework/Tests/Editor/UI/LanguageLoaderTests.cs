using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using WorkflowKit.Resources;
using WorkflowKit.Strings;

namespace WorkflowKit.Tests
{
    public sealed class LanguageLoaderTests
    {
        private sealed class Provider : IAssetProvider
        {
            public readonly Dictionary<string, TaskCompletionSource<StringLanguageAsset>> Pending = new();
            public readonly List<string> Released = new();
            public async Task<AssetLease<T>> LoadAsync<T>(string key, CancellationToken cancellation = default) where T : UnityEngine.Object
            {
                var asset = await Pending[key].Task;
                return new AssetLease<T>((T)(UnityEngine.Object)asset, () => Released.Add(key));
            }
        }

        [Test]
        public async Task NewerLanguageRequestWinsAndOldLeasesAreReleased()
        {
            var ko = ScriptableObject.CreateInstance<StringLanguageAsset>();
            var en = ScriptableObject.CreateInstance<StringLanguageAsset>();
            try
            {
                ko.Configure("test", "KO", new[] { new StringLanguageRecord { tid = 1, key = "hp", field = "STR", value = "체력" } });
                en.Configure("test", "EN", new[] { new StringLanguageRecord { tid = 1, key = "hp", field = "STR", value = "Health" } });
                var provider = new Provider();
                provider.Pending["old"] = new TaskCompletionSource<StringLanguageAsset>();
                provider.Pending["ko"] = new TaskCompletionSource<StringLanguageAsset>();
                provider.Pending["en"] = new TaskCompletionSource<StringLanguageAsset>();
                provider.Pending["ko"].SetResult(ko);
                provider.Pending["en"].SetResult(en);
                using var resources = new ResourceManager(provider);
                using var manager = new LanguageManager(new[] { ko }, "KO", "KO");
                using var loader = new LanguageAssetLoader(resources, manager);
                var old = loader.LoadAsync(new[] { "old" }, "KO");
                Assert.IsTrue(await loader.LoadAsync(new[] { "ko", "en" }, "EN"));
                provider.Pending["old"].SetResult(ko);
                Assert.IsFalse(await old);
                Assert.AreEqual("EN", manager.CurrentLanguage);
                Assert.AreEqual("Health", manager.Get("hp"));
                CollectionAssert.Contains(provider.Released, "old");
                loader.Dispose();
                CollectionAssert.Contains(provider.Released, "ko");
                CollectionAssert.Contains(provider.Released, "en");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ko);
                UnityEngine.Object.DestroyImmediate(en);
            }
        }

        [Test]
        public async Task FailedReplacementKeepsCurrentLanguageAndActiveAssets()
        {
            var ko = ScriptableObject.CreateInstance<StringLanguageAsset>();
            var en = ScriptableObject.CreateInstance<StringLanguageAsset>();
            try
            {
                ko.Configure("test", "KO", new[] { new StringLanguageRecord { tid = 1, key = "hp", field = "STR", value = "체력" } });
                en.Configure("test", "EN", new[] { new StringLanguageRecord { tid = 1, key = "hp", field = "STR", value = "Health" } });
                var provider = new Provider();
                provider.Pending["ko"] = new TaskCompletionSource<StringLanguageAsset>();
                provider.Pending["en"] = new TaskCompletionSource<StringLanguageAsset>();
                provider.Pending["bad"] = new TaskCompletionSource<StringLanguageAsset>();
                provider.Pending["ko"].SetResult(ko);
                provider.Pending["en"].SetResult(en);
                provider.Pending["bad"].SetException(new InvalidOperationException("load failed"));
                using var resources = new ResourceManager(provider);
                using var manager = new LanguageManager(new[] { ko }, "KO", "KO");
                using var loader = new LanguageAssetLoader(resources, manager);
                Assert.IsTrue(await loader.LoadAsync(new[] { "ko", "en" }, "EN"));
                Assert.ThrowsAsync<InvalidOperationException>(async () => await loader.LoadAsync(new[] { "bad" }, "KO"));
                Assert.AreEqual("EN", manager.CurrentLanguage);
                Assert.AreEqual("Health", manager.Get("hp"));
                CollectionAssert.DoesNotContain(provider.Released, "ko");
                CollectionAssert.DoesNotContain(provider.Released, "en");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ko);
                UnityEngine.Object.DestroyImmediate(en);
            }
        }
    }
}
