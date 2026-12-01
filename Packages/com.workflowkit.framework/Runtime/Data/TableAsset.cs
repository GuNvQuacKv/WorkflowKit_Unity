using System;
using System.Collections.Generic;
using UnityEngine;

namespace WorkflowKit.Data
{
    [Serializable] public sealed class TableRecord { public string[] cells; public int sourceRow; }
    public sealed class TableAsset : ScriptableObject
    {
        /// <summary>에셋에 저장한 직렬화 데이터를 표로 읽습니다.</summary>
        /// <returns>읽은 표입니다.</returns>
        [SerializeField] private string[] columns = Array.Empty<string>();
        [SerializeField] private List<TableRecord> records = new List<TableRecord>();
        public TableDocument Read()
        {
            var rows = new List<string[]>(records.Count);
            var sourceRows = new List<int>(records.Count);
            foreach (var row in records) { rows.Add(row.cells); sourceRows.Add(row.sourceRow); }
            return new TableDocument(columns, rows, sourceRows);
        }
        /// <summary>표의 내용을 에셋의 직렬화 데이터로 바꿉니다.</summary>
        /// <param name="table">에셋에 담을 표입니다.</param>
        public void Configure(TableDocument table)
        {
            columns = new string[table.ColumnCount];
            for (int i = 0; i < columns.Length; ++i) columns[i] = table.Headers[i];
            records.Clear();
            for (int row = 0; row < table.RowCount; ++row)
            {
                var cells = new string[columns.Length];
                for (int col = 0; col < cells.Length; ++col) cells[col] = table.Row(row)[col];
                records.Add(new TableRecord { cells = cells, sourceRow = table.Row(row).SourceRow });
            }
        }
    }
}
