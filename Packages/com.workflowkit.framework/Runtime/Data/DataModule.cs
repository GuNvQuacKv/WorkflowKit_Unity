using System;
using System.Collections.Generic;
using WorkflowKit.Core;

namespace WorkflowKit.Data
{
    public static class TableValidation
    {
        /// <summary>지정 열의 비어 있는 키와 중복 키를 원본 행 번호로 확인합니다.</summary>
        /// <param name="table">확인할 표입니다.</param>
        /// <param name="column">프로젝트가 식별자로 선택한 헤더입니다.</param>
        public static void ValidateUniqueKey(TableDocument table, string column)
        {
            if (table == null) throw new ArgumentNullException(nameof(table));
            table.Column(column);
            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < table.RowCount; i++)
            {
                var row = table.Row(i);
                string value = row[column].Trim();
                if (string.IsNullOrEmpty(value) || !keys.Add(value))
                    throw new FormatException($"행 {row.SourceRow}, 열 {column}에 빈 키 또는 중복 키가 있습니다. {value}");
            }
        }
    }

    public sealed class TableCatalog
    {
        private readonly Dictionary<string, TableDocument> byKey = new(StringComparer.Ordinal);
        private readonly Dictionary<string, BaseTidDataAsset> typed = new(StringComparer.Ordinal);

        /// <summary>공통 키로 에셋의 데이터를 읽어 등록합니다.</summary>
        /// <param name="key">이 프로젝트에서 사용할 테이블 키입니다.</param>
        /// <param name="asset">임포트한 표 에셋입니다.</param>
        public void Add(string key, TableAsset asset)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("표 키를 지정합니다.", nameof(key));
            if (asset == null) throw new ArgumentNullException(nameof(asset));
            byKey.Add(key, asset.Read());
        }

        /// <summary>등록한 표의 데이터 스냅샷을 가져옵니다.</summary>
        /// <param name="key">조회할 테이블 키입니다.</param>
        /// <returns>지정한 테이블 데이터입니다.</returns>
        public TableDocument Get(string key) => byKey[key];

        /// <summary>프로젝트 이름으로 타입을 가진 TID 에셋을 등록합니다.</summary>
        /// <param name="key">등록과 조회에 사용할 게임 키입니다.</param>
        /// <param name="asset">워크북에서 임포트한 타입이 있는 에셋입니다.</param>
        public void AddTyped(string key, BaseTidDataAsset asset)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("표 키를 지정합니다.", nameof(key));
            if (asset == null) throw new ArgumentNullException(nameof(asset));
            typed.Add(key, asset);
        }

        /// <summary>지정한 키와 행 타입의 에셋을 가져옵니다.</summary>
        /// <typeparam name="TRow">워크북에서 생성한 C# 행 타입입니다.</typeparam>
        /// <param name="key">등록한 프로젝트 키입니다.</param>
        /// <returns>타입과 TID로 조회할 수 있는 에셋입니다.</returns>
        public BaseTidDataAsset<TRow> GetTyped<TRow>(string key) where TRow : class, ITidDataRow =>
            (BaseTidDataAsset<TRow>)typed[key];
    }

    public sealed class DataModule : IFrameworkModule
    {
        /// <summary>게임별 테이블을 등록할 조회 서비스를 만듭니다.</summary>
        /// <param name="context">서비스가 사용할 월드 문맥입니다.</param>
        public void Register(ModuleContext context) => context.Services.Register(new TableCatalog());
    }
}
