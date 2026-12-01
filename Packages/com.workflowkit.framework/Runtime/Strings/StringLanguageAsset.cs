using System;
using System.Collections.Generic;
using UnityEngine;

namespace WorkflowKit.Strings
{
    /// <summary>언어별 에셋에 저장할 문구의 TID, 키, 필드와 값입니다.</summary>
    [Serializable]
    public struct StringLanguageRecord
    {
        public int tid;
        public string key;
        public string field;
        public string value;
        public string referenceKey;
    }

    /// <summary>워크북 하나에서 언어 하나의 문구를 직렬화합니다.</summary>
    public sealed class StringLanguageAsset : ScriptableObject
    {
        [SerializeField] private string tableName;
        [SerializeField] private string languageCode;
        [SerializeField] private List<StringLanguageRecord> entries = new();

        public string TableName => tableName;
        public string LanguageCode => languageCode;
        public IReadOnlyList<StringLanguageRecord> Entries => entries.AsReadOnly();

        /// <summary>언어 하나의 임포트 결과를 직렬화합니다.</summary>
        /// <param name="table">원본 워크북 이름입니다.</param>
        /// <param name="code">검증할 언어 코드입니다.</param>
        /// <param name="records">TID와 문자열 필드의 파싱 결과입니다.</param>
        public void Configure(string table, string code, IEnumerable<StringLanguageRecord> records)
        {
            if (string.IsNullOrWhiteSpace(table)) throw new ArgumentException("문자열 표 이름을 지정해 주세요.", nameof(table));
            string normalized = StringLanguageCode.Normalize(code);
            var data = new List<StringLanguageRecord>(records ?? throw new ArgumentNullException(nameof(records)));
            tableName = table;
            languageCode = normalized;
            entries = data;
        }
    }
}
