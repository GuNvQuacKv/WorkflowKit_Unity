using System;
using System.Collections.Generic;

namespace WorkflowKit.Strings
{
    /// <summary>런타임 문자열 서비스에서 사용하는 키 조회 계약입니다.</summary>
    public interface IStringLookup
    {
        /// <summary>키와 언어에 연결된 표시 문자열을 찾습니다.</summary>
        /// <param name="key">문자열을 식별할 키입니다.</param>
        /// <param name="locale">요청 언어입니다.</param>
        /// <returns>표시할 문자열입니다.</returns>
        string Get(string key, string locale);
    }

    /// <summary>언어별 문자열 에셋을 메모리에서 인덱싱하고 대체 언어를 제공하는 카탈로그입니다.</summary>
    public sealed class StringLanguageCatalog : IStringLookup
    {
        public const int MaxReferenceDepth = 16;
        private readonly Dictionary<string, Dictionary<string, StringLanguageRecord>> languages = new(StringComparer.Ordinal);
        private readonly Dictionary<(string Table, int Tid, string Field), string> keysByField = new();
        public string FallbackCode { get; }

        /// <summary>로드한 언어 에셋과 대체 언어를 연결합니다.</summary>
        /// <param name="assets">프로젝트가 직접 로드한 언어별 에셋입니다.</param>
        /// <param name="fallbackCode">빈 번역이나 누락 언어에 사용할 코드입니다.</param>
        public StringLanguageCatalog(IEnumerable<StringLanguageAsset> assets, string fallbackCode = "KO")
        {
            if (assets == null) throw new ArgumentNullException(nameof(assets));
            FallbackCode = StringLanguageCode.Normalize(fallbackCode);
            var tableLocales = new HashSet<(string Table, string Language)>();
            var tables = new HashSet<string>(StringComparer.Ordinal);
            foreach (var asset in assets)
            {
                if (asset == null) throw new ArgumentException("비어 있는 언어 에셋이 있습니다.", nameof(assets));
                string code = StringLanguageCode.Normalize(asset.LanguageCode);
                if (!tableLocales.Add((asset.TableName, code)))
                    throw new FormatException($"'{asset.TableName}'의 언어 에셋이 중복됩니다. {code}");
                tables.Add(asset.TableName);
                if (!languages.TryGetValue(code, out var records))
                    languages.Add(code, records = new Dictionary<string, StringLanguageRecord>(StringComparer.Ordinal));

                foreach (var record in asset.Entries)
                {
                    var location = (asset.TableName, record.tid, record.field);
                    if (string.IsNullOrWhiteSpace(record.key) || !records.TryAdd(record.key, record))
                        throw new FormatException($"언어 {code}에서 문자열 키가 비어 있거나 중복됩니다. {record.key}");
                    if (keysByField.TryGetValue(location, out string key) && key != record.key)
                        throw new FormatException($"'{asset.TableName}'의 TID {record.tid}, '{record.field}' 키가 언어마다 다릅니다.");
                    keysByField[location] = record.key;
                }
            }

            foreach (string table in tables)
                if (!tableLocales.Contains((table, FallbackCode)))
                    throw new FormatException($"'{table}'의 대체 언어 에셋을 먼저 연결해 주세요. {FallbackCode}");
        }

        /// <summary>요청 언어 또는 대체 언어에서 문자열을 조회합니다.</summary>
        /// <param name="key">공유 문구를 포함한 문자열 키입니다.</param>
        /// <param name="locale">표시 언어입니다.</param>
        /// <param name="value">조회한 문구입니다.</param>
        /// <returns>키를 해결했으면 참입니다.</returns>
        public bool TryGet(string key, string locale, out string value)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(key)) return false;
            string code = StringLanguageCode.Normalize(locale);
            languages.TryGetValue(code, out var localized);
            languages.TryGetValue(FallbackCode, out var fallback);
            int remaining = MaxReferenceDepth;
            while (remaining-- > 0)
            {
                if (localized != null && localized.TryGetValue(key, out var entry) && !string.IsNullOrEmpty(entry.value))
                {
                    value = entry.value;
                    return true;
                }
                if (fallback == null || !fallback.TryGetValue(key, out var baseEntry)) return false;
                if (string.IsNullOrEmpty(baseEntry.referenceKey))
                {
                    value = baseEntry.value ?? "";
                    return true;
                }
                key = baseEntry.referenceKey;
            }
            return false;
        }

        /// <summary>키를 요청 언어로 읽고 필요하면 대체 언어를 적용합니다.</summary>
        /// <param name="key">조회할 문자열 키입니다.</param>
        /// <param name="locale">표시할 언어 코드입니다.</param>
        /// <returns>키가 가리키는 문구입니다.</returns>
        public string Get(string key, string locale) => TryGet(key, locale, out var value) ? value :
            throw new KeyNotFoundException($"문자열 키 또는 참조를 찾지 못했습니다. {key}");

        /// <summary>지정한 표·TID·필드에서 문자열 키와 값을 찾습니다.</summary>
        /// <param name="key">표 이름과 TID를 가진 문자열 위치입니다.</param>
        /// <param name="locale">표시할 언어입니다.</param>
        /// <param name="value">조회한 문구입니다.</param>
        /// <returns>위치와 문구를 해결했으면 참입니다.</returns>
        internal bool TryGet(StringKey key, string locale, out string value)
        {
            value = null;
            return keysByField.TryGetValue((key.Table, key.Tid, key.Field), out string name) &&
                TryGet(name, locale, out value);
        }

        /// <summary>같은 TID의 이름이나 설명을 표 이름과 필드로 조회합니다.</summary>
        /// <param name="table">원본 XLSX 파일 이름입니다.</param>
        /// <param name="tid">문자열 행의 정수 식별자입니다.</param>
        /// <param name="field">STR, NAME, DESC 같은 필드입니다.</param>
        /// <param name="locale">표시할 언어 코드입니다.</param>
        /// <returns>키에 연결된 문구입니다.</returns>
        public string Get(string table, int tid, string field, string locale) =>
            keysByField.TryGetValue((table, tid, field.ToUpperInvariant()), out string key) ? Get(key, locale) :
                throw new KeyNotFoundException($"문자열 위치를 찾지 못했습니다. {table} / {tid} / {field}");
    }
}
