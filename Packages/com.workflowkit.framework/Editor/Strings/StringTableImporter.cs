using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using WorkflowKit.Core;
using WorkflowKit.Data;
using WorkflowKit.Data.Editor;

namespace WorkflowKit.Strings.Editor
{
    public static class StringTableImporter
    {
        private const string ImportMenu = "Window/WorkflowKit/Strings/Import Selected XLSX Profile";
        private static readonly HashSet<string> Metadata = new(StringComparer.Ordinal)
        {
            "KEY", "REF", "COMMENT", "SPEAKER", "SOURCE", "USAGE", "CONTEXT",
            "FORMAT_ROLE", "REFERENCES", "REVIEW_NOTE", "DUPLICATES"
        };
        private static readonly string[] MetadataPrefixes = { "KEY_", "REF_", "COMMENT_", "SPEAKER_", "SOURCE_", "USAGE_", "CONTEXT_" };

        /// <summary>문자열 워크북을 검증해 언어별 Asset으로 저장합니다.</summary>
        /// <param name="profile">원본, 출력 경로와 대체 언어 설정입니다.</param>
        /// <returns>워크북에 정의된 언어별 에셋입니다.</returns>
        public static IReadOnlyList<StringLanguageAsset> Import(XlsxStringImportProfile profile) => Import(profile, null);

        /// <summary>선택한 언어 또는 워크북의 모든 언어를 임포트합니다.</summary>
        /// <param name="profile">원본, 출력 경로와 대체 언어 설정입니다.</param>
        /// <param name="language">가져올 언어이며, null이면 전체를 저장합니다.</param>
        /// <returns>선택한 언어의 에셋입니다.</returns>
        public static IReadOnlyList<StringLanguageAsset> Import(XlsxStringImportProfile profile, string language)
        {
            var tables = Read(profile);
            if (!string.IsNullOrWhiteSpace(language))
            {
                string code = StringLanguageCode.Normalize(language);
                if (!tables.TryGetValue(code, out var records)) throw new FormatException($"워크북에 없는 언어입니다. {code}");
                tables = new Dictionary<string, List<StringLanguageRecord>>(StringComparer.Ordinal) { [code] = records };
            }
            string path = string.IsNullOrWhiteSpace(profile.outputPath)
                ? $"Assets/03.AddressableAsset/Strings/{profile.BookName}.asset" : ProjectPath.AssetFolder(profile.outputPath);
            if (Path.GetExtension(path) != ".asset") throw new ArgumentException("문자열 출력 경로는 .asset 이름으로 지정해 주세요.");
            string stem = path.Substring(0, path.Length - ".asset".Length);
            var outputs = tables.Keys.ToDictionary(code => code,
                code => TableAssetWriter.CheckOutput($"{stem}_{code}.asset", typeof(StringLanguageAsset)));

            var assets = new List<StringLanguageAsset>(tables.Count);
            foreach (var pair in tables)
            {
                var prepared = ScriptableObject.CreateInstance<StringLanguageAsset>();
                try
                {
                    prepared.Configure(profile.BookName, pair.Key, pair.Value);
                    assets.Add((StringLanguageAsset)TableAssetWriter.Save(prepared, outputs[pair.Key]));
                }
                finally
                {
                    if (prepared != null && !AssetDatabase.Contains(prepared)) UnityEngine.Object.DestroyImmediate(prepared);
                }
            }
            return assets;
        }

        /// <summary>언어 접미사, TID, 키와 대체 언어를 검증한 레코드를 읽습니다.</summary>
        /// <param name="profile">읽을 워크북과 문자열 규칙입니다.</param>
        /// <returns>표에 나타난 언어별 레코드입니다.</returns>
        internal static Dictionary<string, List<StringLanguageRecord>> Read(XlsxStringImportProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            string fallback = StringLanguageCode.Normalize(profile.fallbackLanguage);
            using var stream = profile.OpenWorkbook();
            var rows = new XlsxTableReader(profile.sheetName).ReadRows(stream);
            var header = rows.FirstOrDefault(row => row.Cells.Any(cell => cell.Value.Text.Trim().Equals("TID", StringComparison.OrdinalIgnoreCase)))
                ?? throw new FormatException("문자열 표에 TID 헤더가 필요합니다.");

            var headerColumns = new Dictionary<string, int>(StringComparer.Ordinal);
            var localized = new Dictionary<(string Field, string Code), int>();
            var fieldNames = new List<string>();
            var output = new Dictionary<string, List<StringLanguageRecord>>(StringComparer.Ordinal);
            var extra = new HashSet<string>(profile.extraMetadataColumns ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            foreach (var cell in header.Cells)
            {
                string name = cell.Value.Text.Trim().ToUpperInvariant();
                if (name.Length == 0) continue;
                if (!headerColumns.TryAdd(name, cell.Key)) throw new FormatException($"행 {header.Number}에 중복 열 '{name}'이 있습니다.");
                if (name == "TID" || Metadata.Contains(name) || extra.Contains(name) ||
                    MetadataPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))) continue;
                int split = name.LastIndexOf('_');
                if (split <= 0 || !StringLanguageCode.TryNormalize(name.Substring(split + 1), out string code))
                    throw new FormatException($"행 {header.Number}, 열 '{name}'의 언어 접미사를 확인해 주세요.");
                string field = name.Substring(0, split);
                if (!localized.TryAdd((field, code), cell.Key))
                    throw new FormatException($"필드 '{field}'의 언어 '{code}'가 중복됩니다. 별칭을 포함해 하나의 열을 사용해 주세요.");
                if (!fieldNames.Contains(field)) fieldNames.Add(field);
                if (!output.ContainsKey(code)) output.Add(code, new List<StringLanguageRecord>());
            }
            if (fieldNames.Count == 0) throw new FormatException("STR_KO 또는 NAME_KO처럼 언어가 붙은 열이 필요합니다.");
            foreach (string field in fieldNames)
                if (!localized.ContainsKey((field, fallback)))
                    throw new FormatException($"필드 '{field}'에 대체 언어 '{fallback}' 열이 필요합니다.");

            int tidColumn = headerColumns["TID"];
            var seenTids = new HashSet<int>();
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            var referenced = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in rows.Where(row => row.Number > header.Number))
            {
                string tidText = row[tidColumn].Text.Trim();
                if (tidText.Length == 0)
                {
                    if (localized.Values.Any(column => row[column].Text.Length > 0) ||
                        headerColumns.Any(column => (column.Key == "KEY" || column.Key.StartsWith("KEY_", StringComparison.Ordinal)) &&
                            row[column.Value].Text.Trim().Length > 0))
                        throw new FormatException($"행 {row.Number}에 문자열이 있고 TID가 비었습니다.");
                    continue;
                }
                if (!int.TryParse(tidText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int tid) || tid < 0 || !seenTids.Add(tid))
                    throw new FormatException($"행 {row.Number}에 올바른 고유 TID가 필요합니다. {tidText}");

                foreach (string field in fieldNames)
                {
                    string key = MetadataValue(row, headerColumns, "KEY_" + field);
                    string oldKey = field == fieldNames[0] ? MetadataValue(row, headerColumns, "KEY") : "";
                    if (key.Length > 0 && oldKey.Length > 0 && key != oldKey)
                        throw new FormatException($"행 {row.Number}의 KEY와 KEY_{field} 값이 다릅니다.");
                    string expected = $"{profile.BookName}_{field}_{tid.ToString(CultureInfo.InvariantCulture)}";
                    key = key.Length > 0 ? key : oldKey.Length > 0 ? oldKey : expected;
                    if ((!profile.allowCustomKeys && key != expected) || key.Any(char.IsWhiteSpace) || !seenKeys.Add(key))
                        throw new FormatException($"행 {row.Number}의 KEY_{field}가 규칙과 다르거나 중복됩니다. {key}");

                    string reference = MetadataValue(row, headerColumns, "REF_" + field);
                    if (reference.Length > 0)
                    {
                        if (reference == key || row[localized[(field, fallback)]].Text.Length > 0)
                            throw new FormatException($"행 {row.Number}에 '{key}'의 본문과 REF 또는 자기 참조가 있습니다.");
                        referenced.Add(key, reference);
                    }

                    foreach (var language in output)
                    {
                        string value = localized.TryGetValue((field, language.Key), out int column) ? row[column].Text : "";
                        if (language.Key != fallback && value.Length == 0) continue;
                        language.Value.Add(new StringLanguageRecord
                        {
                            tid = tid, key = key, field = field, value = value,
                            referenceKey = language.Key == fallback ? reference : ""
                        });
                    }
                }
            }

            foreach (string key in referenced.Keys)
            {
                string current = key;
                var visited = new HashSet<string>(StringComparer.Ordinal);
                int depth = 1;
                while (referenced.TryGetValue(current, out string next))
                {
                    if (!visited.Add(current) || ++depth > TextArgNode.MaxDepth)
                        throw new FormatException($"문자열 참조에 순환 또는 {TextArgNode.MaxDepth}단계 초과가 있습니다. {key}");
                    current = next;
                }
            }
            return output;
        }

        /// <summary>지정한 메타데이터 열의 앞뒤 공백을 뺀 값을 읽습니다.</summary>
        /// <param name="row">읽을 XLSX 행입니다.</param>
        /// <param name="columns">이름으로 조회하는 헤더입니다.</param>
        /// <param name="name">메타데이터 열의 이름입니다.</param>
        /// <returns>저장된 메타데이터 또는 빈 문자열입니다.</returns>
        private static string MetadataValue(XlsxRow row, Dictionary<string, int> columns, string name) =>
            columns.TryGetValue(name, out int index) ? row[index].Text.Trim() : "";

        /// <summary>기존 표 에셋을 사용하던 호출부에 문자열 조회를 제공합니다.</summary>
        /// <param name="asset">이전 포맷의 데이터 표입니다.</param>
        /// <param name="keyColumn">키의 열 이름입니다.</param>
        /// <param name="fallbackLocale">대체 언어 열입니다.</param>
        /// <returns>이전 포맷의 문자열 조회 테이블입니다.</returns>
        public static StringTable Compile(TableAsset asset, string keyColumn, string fallbackLocale)
        {
            if (asset == null) throw new ArgumentNullException(nameof(asset));
            return new StringTable(asset.Read(), keyColumn, fallbackLocale);
        }

        /// <summary>선택한 에셋이 문자열 XLSX 프로필인지 확인합니다.</summary>
        /// <returns>임포트를 실행할 수 있으면 참입니다.</returns>
        [MenuItem(ImportMenu, true)]
        private static bool CanImport() => Selection.activeObject is XlsxStringImportProfile;

        /// <summary>선택한 XLSX로 언어별 Asset을 생성하고 결과를 선택합니다.</summary>
        [MenuItem(ImportMenu)]
        private static void ImportSelected() =>
            Selection.objects = Import((XlsxStringImportProfile)Selection.activeObject).Cast<UnityEngine.Object>().ToArray();
    }
}
