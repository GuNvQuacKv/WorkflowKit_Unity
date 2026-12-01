using System;
using System.Collections.Generic;
using System.Globalization;

namespace WorkflowKit.Data
{
    public interface ITableReader
    {
        /// <summary>입력 스트림을 표로 읽습니다.</summary>
        /// <param name="stream">표 입력입니다.</param>
        /// <returns>파싱한 표입니다.</returns>
        TableDocument Read(System.IO.Stream stream);
    }
    public interface IRowMapper<T>
    {
        /// <summary>표의 행을 게임에서 사용할 타입으로 매핑합니다.</summary>
        /// <param name="row">읽을 행입니다.</param>
        /// <returns>변환한 값입니다.</returns>
        T Map(TableRow row);
    }
    public interface IRowValidator<T>
    {
        /// <summary>매핑 결과를 확인합니다.</summary>
        /// <param name="value">검증할 값입니다.</param>
        /// <param name="sourceRow">원본 행 번호입니다.</param>
        void Validate(T value, int sourceRow);
    }

    public sealed class TableDocument
    {
        private readonly string[] headers;
        private readonly string[][] rows;
        private readonly int[] sourceRows;
        private readonly Dictionary<string, int> columns = new Dictionary<string, int>(StringComparer.Ordinal);
        public IReadOnlyList<string> Headers => Array.AsReadOnly(headers);
        public int RowCount => rows.Length;
        public int ColumnCount => headers.Length;
        /// <summary>표의 헤더와 원본 행 번호를 보존한 스냅샷을 만듭니다.</summary>
        /// <param name="headers">표의 열 이름입니다.</param>
        /// <param name="rows">데이터 행입니다.</param>
        /// <param name="sourceRowNumbers">선택적으로 제공하는 원본 행 번호입니다.</param>
        public TableDocument(IReadOnlyList<string> headers, IReadOnlyList<string[]> rows, IReadOnlyList<int> sourceRowNumbers = null)
        {
            if (headers == null || headers.Count == 0) throw new FormatException("A table needs a header.");
            this.headers = new string[headers.Count];
            for (int i = 0; i < headers.Count; ++i)
            {
                string header = (headers[i] ?? "").Trim().TrimStart('\uFEFF');
                if (header.Length == 0 || columns.ContainsKey(header))
                    throw new FormatException($"Empty or duplicate column: '{header}'.");
                this.headers[i] = header;
                columns.Add(header, i);
            }
            this.rows = new string[rows?.Count ?? 0][];
            if (sourceRowNumbers != null && sourceRowNumbers.Count != this.rows.Length)
                throw new ArgumentException("Source row count does not match data rows.");
            sourceRows = new int[this.rows.Length];
            for (int i = 0; i < this.rows.Length; ++i)
            {
                if (rows[i] == null || rows[i].Length != headers.Count)
                    throw new FormatException($"Row {i + 2} has {rows[i]?.Length ?? 0} cells; expected {headers.Count}.");
                this.rows[i] = (string[])rows[i].Clone();
                sourceRows[i] = sourceRowNumbers != null ? sourceRowNumbers[i] : i + 2;
            }
        }
        /// <summary>헤더 이름으로 열 인덱스를 찾습니다.</summary>
        /// <param name="name">조회할 헤더입니다.</param>
        /// <returns>열의 인덱스입니다.</returns>
        public int Column(string name) => columns.TryGetValue(name, out var index) ? index :
            throw new FormatException($"Column missing: {name}.");
        /// <summary>헤더를 조회하고 해당 열이 존재하는지 반환합니다.</summary>
        /// <param name="name">확인할 열 이름입니다.</param>
        /// <param name="index">찾은 열 인덱스입니다.</param>
        /// <returns>열이 있으면 참입니다.</returns>
        public bool TryGetColumn(string name, out int index) => columns.TryGetValue(name, out index);

        /// <summary>요청한 셀을 반환합니다.</summary>
        /// <param name="row">행 인덱스입니다.</param>
        /// <param name="column">열 인덱스입니다.</param>
        /// <returns>셀 문자열입니다.</returns>
        internal string Cell(int row, int column) => rows[row][column] ?? "";
        /// <summary>원본에서의 행 번호를 가져옵니다.</summary>
        /// <param name="row">표 안의 행 인덱스입니다.</param>
        /// <returns>저장한 원본 행 번호입니다.</returns>
        internal int SourceRow(int row) => sourceRows[row];
        /// <summary>행 데이터를 읽을 접근자를 만듭니다.</summary>
        /// <param name="index">행의 인덱스입니다.</param>
        /// <returns>선택한 행입니다.</returns>
        public TableRow Row(int index)
        {
            if (index < 0 || index >= rows.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return new TableRow(this, index);
        }
    }

    public readonly struct TableRow
    {
        private readonly TableDocument table;
        private readonly int index;
        /// <summary>표와 행 인덱스를 연결합니다.</summary>
        /// <param name="table">행이 소속된 표입니다.</param>
        /// <param name="index">선택한 행 인덱스입니다.</param>
        internal TableRow(TableDocument table, int index) { this.table = table; this.index = index; }
        public int SourceRow => table.SourceRow(index);
        public string this[string name] => table.Cell(index, table.Column(name));
        public string this[int column] => table.Cell(index, column);
        /// <summary>이름으로 셀을 읽고 지정한 타입으로 변환합니다.</summary>
        /// <typeparam name="T">대상 자료형입니다.</typeparam>
        /// <param name="name">열 이름입니다.</param>
        /// <returns>변환한 값입니다.</returns>
        public T Read<T>(string name) => (T)TableValue.Convert(this[name], typeof(T), SourceRow, name);
    }

    public static class TableValue
    {
        /// <summary>원본 셀을 지정한 타입으로 해석합니다.</summary>
        /// <param name="text">원본 문자열입니다.</param>
        /// <param name="target">목표 자료형입니다.</param>
        /// <param name="row">오류를 표시할 원본 행 번호입니다.</param>
        /// <param name="column">오류를 표시할 열입니다.</param>
        /// <returns>변환한 값입니다.</returns>
        public static object Convert(string text, Type target, int row = 0, string column = "")
        {
            try
            {
                if (target == typeof(string)) return text;
                Type nullable = Nullable.GetUnderlyingType(target);
                if (nullable != null && string.IsNullOrWhiteSpace(text)) return null;
                target = nullable ?? target;
                if (target.IsArray)
                {
                    Type element = target.GetElementType();
                    string[] entries = string.IsNullOrWhiteSpace(text) ? Array.Empty<string>() : text.Split(',');
                    Array array = Array.CreateInstance(element, entries.Length);
                    for (int i = 0; i < entries.Length; ++i) array.SetValue(Convert(entries[i], element, row, column), i);
                    return array;
                }
                if (target.IsEnum) return Enum.Parse(target, text.Trim(), true);
                if (target == typeof(bool))
                {
                    string value = text.Trim();
                    if (value == "1") return true;
                    if (value == "0") return false;
                    return bool.Parse(value);
                }
                return System.Convert.ChangeType(text.Trim(), target, CultureInfo.InvariantCulture);
            }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is ArgumentException)
            { throw new FormatException($"Row {row}, column '{column}': cannot read '{text}' as {target.Name}.", ex); }
        }
    }

    public sealed class TablePipeline<T>
    {
        private readonly ITableReader reader;
        private readonly IRowMapper<T> mapper;
        private readonly IRowValidator<T> validator;
        /// <summary>행별 자료형 변환과 검증 단계를 구성합니다.</summary>
        /// <param name="reader">표를 읽을 파서입니다.</param>
        /// <param name="mapper">행을 게임 타입으로 변환할 함수입니다.</param>
        /// <param name="validator">변환한 행을 검증할 선택 구현입니다.</param>
        public TablePipeline(ITableReader reader, IRowMapper<T> mapper, IRowValidator<T> validator = null)
        {
            this.reader = reader ?? throw new ArgumentNullException(nameof(reader));
            this.mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            this.validator = validator;
        }
        /// <summary>표를 읽고 모든 행을 매핑 및 검증합니다.</summary>
        /// <param name="stream">입력을 읽을 스트림입니다.</param>
        /// <returns>변환된 행 목록입니다.</returns>
        public IReadOnlyList<T> Import(System.IO.Stream stream)
        {
            var table = reader.Read(stream);
            var values = new List<T>(table.RowCount);
            for (int i = 0; i < table.RowCount; ++i)
            {
                var row = table.Row(i);
                T value = mapper.Map(row);
                validator?.Validate(value, row.SourceRow);
                values.Add(value);
            }
            return values.AsReadOnly();
        }
    }
}
