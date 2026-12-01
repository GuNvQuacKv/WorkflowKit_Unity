using System;
using WorkflowKit.Data;
using System.Collections.Generic;
using System.Globalization;

namespace WorkflowKit.Strings
{
    public sealed class StringTable : IStringLookup
    {
        private readonly TableDocument table;
        private readonly Dictionary<string, int> keys = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly int keyIndex;
        private readonly int fallbackIndex;
        /// <summary>테이블에서 문자열 키와 기본 언어를 연결합니다.</summary>
        /// <param name="table">번역 표입니다.</param>
        /// <param name="keyColumn">문자열 키가 있는 열입니다.</param>
        /// <param name="fallbackLocale">언어가 누락되었을 때 조회할 열입니다.</param>
        public StringTable(TableDocument table, string keyColumn, string fallbackLocale)
        {
            this.table = table ?? throw new ArgumentNullException(nameof(table));
            keyIndex = table.Column(keyColumn ?? throw new ArgumentNullException(nameof(keyColumn)));
            fallbackIndex = table.Column(fallbackLocale ?? throw new ArgumentNullException(nameof(fallbackLocale)));
            if (keyIndex == fallbackIndex) throw new FormatException("문자열 키 열과 대체 언어 열은 서로 달라야 합니다.");
            for (int i = 0; i < table.RowCount; ++i)
            {
                var row = table.Row(i);
                string key = row[keyIndex];
                if (string.IsNullOrWhiteSpace(key) || !keys.TryAdd(key, i))
                    throw new FormatException($"행 {row.SourceRow}, 열 '{keyColumn}'에 빈 문자열 키나 중복 키가 있습니다.");
            }
        }
        /// <summary>키와 언어로 문구를 조회합니다.</summary>
        /// <param name="key">문자열 키입니다.</param>
        /// <param name="locale">선택 언어 열입니다.</param>
        /// <returns>선택 또는 기본 언어 문구입니다.</returns>
        public string Get(string key, string locale)
        {
            if (!keys.TryGetValue(key, out int row)) throw new KeyNotFoundException($"String key missing: {key}.");
            var record = table.Row(row);
            if (locale != null && table.TryGetColumn(locale, out int selected) && selected != keyIndex)
            {
                string value = record[selected];
                if (value.Length > 0) return value;
            }
            return record[fallbackIndex];
        }
        /// <summary>조회하고 포맷 인자를 적용합니다.</summary>
        /// <param name="key">문자열 키입니다.</param>
        /// <param name="locale">선택 언어 열입니다.</param>
        /// <param name="args">문구에 대입할 값입니다.</param>
        /// <returns>인자가 적용된 문구입니다.</returns>
        public string Format(string key, string locale, params object[] args) =>
            string.Format(CultureInfo.InvariantCulture, Get(key, locale), args);
    }
}
