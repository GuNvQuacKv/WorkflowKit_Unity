using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace WorkflowKit.Data
{
    public sealed class CsvTableReader : ITableReader
    {
        private readonly char separator;
        /// <summary>구분자를 지정한 CSV 파서를 만듭니다.</summary>
        /// <param name="separator">셀을 나누는 문자입니다.</param>
        public CsvTableReader(char separator = ',')
        {
            if (separator == '"' || separator == '\r' || separator == '\n')
                throw new ArgumentException("Invalid separator.", nameof(separator));
            this.separator = separator;
        }
        /// <summary>CSV 스트림에서 데이터를 읽습니다.</summary>
        /// <param name="stream">읽을 스트림입니다.</param>
        /// <returns>파싱한 표입니다.</returns>
        public TableDocument Read(Stream stream)
        {
            using (var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true))
                return Parse(reader.ReadToEnd());
        }
        /// <summary>CSV 문자열의 열과 행을 파싱합니다.</summary>
        /// <param name="text">읽을 CSV 텍스트입니다.</param>
        /// <returns>파싱한 표입니다.</returns>
        public TableDocument Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            var records = new List<string[]>();
            var record = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false, closedQuote = false, used = false;
            int start = text.Length > 0 && text[0] == '\uFEFF' ? 1 : 0;
            for (int i = start; i < text.Length; ++i)
            {
                char ch = text[i];
                if (quoted)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); ++i; }
                        else { quoted = false; closedQuote = true; }
                    }
                    else if (ch == '\r')
                    { cell.Append('\n'); if (i + 1 < text.Length && text[i + 1] == '\n') ++i; }
                    else cell.Append(ch);
                    continue;
                }
                if (ch == separator)
                {
                    record.Add(cell.ToString()); cell.Clear(); closedQuote = false; used = true;
                }
                else if (ch == '\r' || ch == '\n')
                {
                    if (used || record.Count > 0 || cell.Length > 0)
                    { record.Add(cell.ToString()); records.Add(record.ToArray()); }
                    record.Clear(); cell.Clear(); closedQuote = false; used = false;
                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') ++i;
                }
                else if (ch == '"' && cell.Length == 0 && !closedQuote)
                { quoted = true; used = true; }
                else
                {
                    if (ch == '"' || closedQuote) throw new FormatException($"Invalid CSV quote near character {i}.");
                    cell.Append(ch); used = true;
                }
            }
            if (quoted) throw new FormatException("Unclosed CSV quote.");
            if (used || record.Count > 0 || cell.Length > 0)
            { record.Add(cell.ToString()); records.Add(record.ToArray()); }
            if (records.Count == 0) throw new FormatException("CSV is empty.");
            var header = records[0];
            records.RemoveAt(0);
            return new TableDocument(header, records);
        }
    }
}
