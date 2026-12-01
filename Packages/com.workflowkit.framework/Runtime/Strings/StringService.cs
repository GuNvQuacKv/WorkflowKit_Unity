using System;
using System.Globalization;
using WorkflowKit.Core;

namespace WorkflowKit.Strings
{
    public sealed class StringService
    {
        private readonly IStringLookup table;
        public string Locale { get; private set; }

        /// <summary>문자열 표와 기본 조회 언어를 연결합니다.</summary>
        /// <param name="table">키와 언어 열을 담은 표입니다.</param>
        /// <param name="locale">현재 화면에 사용할 언어입니다.</param>
        public StringService(IStringLookup table, string locale)
        {
            this.table = table ?? throw new ArgumentNullException(nameof(table));
            SetLocale(locale);
        }

        /// <summary>이후 문자열 조회에서 사용할 언어를 적용합니다.</summary>
        /// <param name="locale">프로젝트의 언어 열 이름입니다.</param>
        public void SetLocale(string locale)
        {
            if (string.IsNullOrWhiteSpace(locale)) throw new ArgumentException("언어를 지정합니다.", nameof(locale));
            Locale = locale;
        }

        /// <summary>현재 언어에서 키가 가리키는 문구를 가져옵니다.</summary>
        /// <param name="key">조회할 문자열 키입니다.</param>
        /// <returns>선택 언어 또는 기본 언어의 텍스트입니다.</returns>
        public string Get(string key) => table.Get(key, Locale);

        /// <summary>문구에서 지정된 포맷 위치에 인자를 넣습니다.</summary>
        /// <param name="key">포맷 문자열 키입니다.</param>
        /// <param name="arguments">문구에 삽입할 인자입니다.</param>
        /// <returns>인자가 적용된 문구입니다.</returns>
        public string Format(string key, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, table.Get(key, Locale), arguments);
    }

    public sealed class StringsModule : IFrameworkModule
    {
        private readonly IStringLookup table;
        private readonly string locale;

        /// <summary>프로젝트가 준비한 번역 표와 초기 언어를 연결합니다.</summary>
        /// <param name="table">번역 키와 언어 열을 가진 표입니다.</param>
        /// <param name="locale">프로젝트의 초기 언어입니다.</param>
        public StringsModule(IStringLookup table, string locale)
        {
            this.table = table ?? throw new ArgumentNullException(nameof(table));
            this.locale = locale;
        }

        /// <summary>문자열 조회 서비스를 등록합니다.</summary>
        /// <param name="context">서비스를 제공할 문맥입니다.</param>
        public void Register(ModuleContext context) => context.Services.Register(new StringService(table, locale));
    }
}
