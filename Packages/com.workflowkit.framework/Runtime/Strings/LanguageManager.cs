using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WorkflowKit.Core;

namespace WorkflowKit.Strings
{
    /// <summary>로드한 문자열 에셋과 현재 언어를 관리하고 화면에 언어 변경을 알립니다.</summary>
    public sealed class LanguageManager : IDisposable
    {
        private StringLanguageCatalog catalog;
        private bool disposed;

        public static LanguageManager Default { get; private set; }
        public static event Action<LanguageManager> DefaultChanged;
        public event Action LanguageChanged;
        public string CurrentLanguage { get; private set; }
        public string FallbackLanguage => catalog.FallbackCode;

        /// <summary>이미 로드한 언어 에셋에서 현재 언어와 대체 언어를 설정합니다.</summary>
        /// <param name="assets">프로젝트가 가져온 언어별 에셋입니다.</param>
        /// <param name="language">초기 언어 코드입니다.</param>
        /// <param name="fallback">없는 번역에 적용할 언어 코드입니다.</param>
        public LanguageManager(IEnumerable<StringLanguageAsset> assets, string language, string fallback = "KO")
        {
            catalog = new StringLanguageCatalog(assets, fallback);
            CurrentLanguage = StringLanguageCode.Normalize(language);
        }

        /// <summary>이미 등록한 에셋에서 조회할 언어를 바꿉니다.</summary>
        /// <param name="code">변경할 언어 코드입니다.</param>
        public void SetLanguage(string code)
        {
            if (disposed) throw new ObjectDisposedException(nameof(LanguageManager));
            string language = StringLanguageCode.Normalize(code);
            if (CurrentLanguage == language) return;
            CurrentLanguage = language;
            LanguageChanged?.Invoke();
        }

        /// <summary>새로 로드한 에셋과 언어를 한 번에 반영합니다.</summary>
        /// <param name="assets">대체 언어 에셋과 새로 읽어 온 언어 에셋입니다.</param>
        /// <param name="code">에셋 교체 후 조회할 언어입니다.</param>
        public void SetLanguage(IEnumerable<StringLanguageAsset> assets, string code)
        {
            if (disposed) throw new ObjectDisposedException(nameof(LanguageManager));
            string language = StringLanguageCode.Normalize(code);
            var next = new StringLanguageCatalog(assets, FallbackLanguage);
            catalog = next;
            CurrentLanguage = language;
            LanguageChanged?.Invoke();
        }

        /// <summary>현재 언어에서 문자열 키를 조회합니다.</summary>
        /// <param name="key">문자열 식별 키입니다.</param>
        /// <param name="value">표시할 번역입니다.</param>
        /// <returns>키와 문구를 확인했으면 참입니다.</returns>
        public bool TryGet(string key, out string value)
        {
            value = null;
            return !disposed && catalog.TryGet(key, CurrentLanguage, out value);
        }

        /// <summary>전역 키 또는 표·TID·필드에서 현재 언어 문구를 조회합니다.</summary>
        /// <param name="key">문자열을 식별할 키입니다.</param>
        /// <param name="value">표시할 번역입니다.</param>
        /// <returns>키와 문구를 확인했으면 참입니다.</returns>
        public bool TryGet(StringKey key, out string value)
        {
            value = null;
            return !disposed && (key.Name != null ? TryGet(key.Name, out value) : catalog.TryGet(key, CurrentLanguage, out value));
        }

        /// <summary>현재 언어의 문구를 반환합니다.</summary>
        /// <param name="key">문자열 식별 키입니다.</param>
        /// <returns>표시할 문자열입니다.</returns>
        public string Get(string key) => catalog.Get(key, CurrentLanguage);

        /// <summary>같은 TID의 문자열을 워크북과 필드로 찾습니다.</summary>
        /// <param name="table">문자열 워크북 이름입니다.</param>
        /// <param name="tid">워크북의 TID입니다.</param>
        /// <param name="field">문자열의 필드입니다.</param>
        /// <returns>표시할 문자열입니다.</returns>
        public string Get(string table, int tid, string field) => catalog.Get(table, tid, field, CurrentLanguage);

        /// <summary>현재 언어의 문구에 표시용 인자를 넣습니다.</summary>
        /// <param name="key">포맷 문자열을 식별할 키입니다.</param>
        /// <param name="arguments">문구의 중괄호 위치에 넣을 값입니다.</param>
        /// <returns>인자가 반영된 문자열입니다.</returns>
        public string Format(string key, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, Get(key), arguments);

        /// <summary>기본 Unity World에 연결된 TMP 뷰에 이 매니저를 공개합니다.</summary>
        internal void PublishDefault()
        {
            if (Default != null) throw new InvalidOperationException("기본 World의 언어 매니저가 이미 등록됐습니다.");
            Default = this;
            DefaultChanged?.Invoke(this);
        }

        /// <summary>이 매니저에 연결된 앱 범위가 끝나면 구독을 정리합니다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            LanguageChanged = null;
            if (Default != this) return;
            Default = null;
            DefaultChanged?.Invoke(null);
        }
    }

    /// <summary>게임이 선택한 문자열 에셋을 ECS 앱 또는 씬 범위에 등록합니다.</summary>
    public sealed class LanguageModule : IFrameworkModule
    {
        private readonly StringLanguageAsset[] assets;
        private readonly string initialLanguage;
        private readonly string fallbackLanguage;
        private readonly bool publishDefault;

        /// <summary>프로젝트가 준비한 언어 에셋과 매니저 정책을 연결합니다.</summary>
        /// <param name="assets">로드 시점에 확보한 언어 에셋입니다.</param>
        /// <param name="initialLanguage">초기 표시 언어입니다.</param>
        /// <param name="fallbackLanguage">언어가 비었을 때 표시할 언어입니다.</param>
        /// <param name="publishDefault">기본 World의 UIConstString에 자동으로 연결할지 지정합니다.</param>
        public LanguageModule(IEnumerable<StringLanguageAsset> assets, string initialLanguage = "KO",
            string fallbackLanguage = "KO", bool publishDefault = true)
        {
            this.assets = assets?.ToArray() ?? throw new ArgumentNullException(nameof(assets));
            this.initialLanguage = initialLanguage;
            this.fallbackLanguage = fallbackLanguage;
            this.publishDefault = publishDefault;
        }

        /// <summary>현재 ECS 범위가 소유하는 언어 매니저를 등록합니다.</summary>
        /// <param name="context">모듈 등록 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            var manager = new LanguageManager(assets, initialLanguage, fallbackLanguage);
            try
            {
                context.Services.Register(manager, ownsLifetime: true);
                if (publishDefault && context.World == Unity.Entities.World.DefaultGameObjectInjectionWorld)
                    manager.PublishDefault();
            }
            catch
            {
                manager.Dispose();
                throw;
            }
        }
    }
}
