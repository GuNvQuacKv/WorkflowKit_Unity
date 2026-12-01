using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace WorkflowKit.Data
{
    /// <summary>표 헤더나 데이터 행을 식별하는 XLSX 채우기 색입니다.</summary>
    public enum XlsxCellFill { None, Red, Magenta, Yellow }

    /// <summary>엑셀이 저장한 표시 전 값과 채우기 색입니다.</summary>
    public readonly struct XlsxCell
    {
        public readonly string Text;
        public readonly XlsxCellFill Fill;

        /// <summary>읽은 셀의 값과 채우기 색을 연결합니다.</summary>
        /// <param name="text">엑셀 내부에 저장된 셀 값입니다.</param>
        /// <param name="fill">표 임포트에서 인식하는 채우기 색입니다.</param>
        internal XlsxCell(string text, XlsxCellFill fill) { Text = text; Fill = fill; }
    }

    /// <summary>원본 행 번호와 열 위치를 보존한 XLSX 행입니다.</summary>
    public sealed class XlsxRow
    {
        public int Number { get; }
        public IReadOnlyDictionary<int, XlsxCell> Cells { get; }

        /// <summary>원본에서 읽은 행 번호와 그 행의 셀을 저장합니다.</summary>
        /// <param name="number">1부터 시작하는 엑셀 행 번호입니다.</param>
        /// <param name="cells">0부터 시작하는 열 번호로 조회할 셀입니다.</param>
        internal XlsxRow(int number, IReadOnlyDictionary<int, XlsxCell> cells) { Number = number; Cells = cells; }

        public XlsxCell this[int column] => Cells.TryGetValue(column, out var cell) ? cell : new XlsxCell("", XlsxCellFill.None);
    }

    /// <summary>OOXML에 저장한 셀 값을 읽습니다. 날짜와 숫자는 저장값으로 읽고,
    /// 수식 셀에는 엑셀에서 저장한 계산 결과가 필요합니다.</summary>
    public sealed class XlsxTableReader : ITableReader
    {
        private readonly string sheetName;
        private readonly int headerRow;
        private static readonly XNamespace SheetNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        /// <summary>엑셀에서 사용할 시트와 헤더를 지정합니다.</summary>
        /// <param name="sheetName">읽을 시트 이름이며 비면 첫 시트를 사용합니다.</param>
        /// <param name="headerRow">1부터 시작하는 헤더 행입니다.</param>
        public XlsxTableReader(string sheetName = "", int headerRow = 1)
        {
            if (headerRow < 1) throw new ArgumentOutOfRangeException(nameof(headerRow));
            this.sheetName = sheetName ?? "";
            this.headerRow = headerRow;
        }
        /// <summary>XLSX 파일의 저장된 셀 값을 읽습니다.</summary>
        /// <param name="stream">엑셀 파일 스트림입니다.</param>
        /// <returns>파싱한 데이터 표입니다.</returns>
        public TableDocument Read(Stream stream)
        {
            var rows = ReadRows(stream, headerRow);
            var header = rows.FirstOrDefault(row => row.Number == headerRow);
            if (header == null || header.Cells.Count == 0) throw new FormatException("헤더 행이 비어 있습니다.");
            var headers = new string[header.Cells.Keys.Max() + 1];
            foreach (var cell in header.Cells) headers[cell.Key] = cell.Value.Text;
            var values = new List<string[]>();
            var numbers = new List<int>();
            foreach (var row in rows.Where(row => row.Number > headerRow))
            {
                if (row.Cells.Values.All(cell => string.IsNullOrEmpty(cell.Text))) continue;
                if (row.Cells.Any(cell => cell.Key >= headers.Length && cell.Value.Text.Length != 0))
                    throw new FormatException($"행 {row.Number}의 셀이 헤더 너비를 벗어났습니다.");
                var fields = new string[headers.Length];
                foreach (var cell in row.Cells.Where(cell => cell.Key < fields.Length)) fields[cell.Key] = cell.Value.Text;
                values.Add(fields);
                numbers.Add(row.Number);
            }
            return new TableDocument(headers, values, numbers);
        }

        /// <summary>헤더를 가정하지 않고 행 번호, 셀, 채우기 색을 읽습니다.</summary>
        /// <param name="stream">XLSX 원본 스트림입니다.</param>
        /// <param name="firstRow">읽기 시작할 원본 행 번호입니다.</param>
        /// <returns>원본에 있는 XLSX 행입니다.</returns>
        public IReadOnlyList<XlsxRow> ReadRows(Stream stream, int firstRow = 1)
        {
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, true))
            {
                var strings = new List<string>();
                var shared = zip.GetEntry("xl/sharedStrings.xml");
                if (shared != null)
                    foreach (var item in ReadXml(shared).Descendants(SheetNs + "si"))
                        strings.Add(string.Concat(item.Descendants(SheetNs + "t").Select(t => t.Value)));
                var workbook = ReadXml(Required(zip, "xl/workbook.xml"));
                var sheet = workbook.Descendants(SheetNs + "sheet").FirstOrDefault(s =>
                    sheetName.Length == 0 || (string)s.Attribute("name") == sheetName);
                if (sheet == null) throw new FormatException($"Workbook sheet missing: {sheetName}.");
                XNamespace relationshipNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
                string id = (string)sheet.Attribute(relationshipNs + "id");
                var relation = ReadXml(Required(zip, "xl/_rels/workbook.xml.rels")).Root.Elements()
                    .FirstOrDefault(r => (string)r.Attribute("Id") == id);
                if (relation == null || (string)relation.Attribute("TargetMode") == "External")
                    throw new FormatException("Invalid workbook sheet relationship.");
                string target = (string)relation.Attribute("Target") ?? "";
                string path = ResolvePart(target);
                var xml = ReadXml(Required(zip, path));
                var fills = ReadCellFills(zip);
                var rows = new List<XlsxRow>();
                foreach (var row in xml.Descendants(SheetNs + "sheetData").Elements(SheetNs + "row"))
                {
                    int number = int.Parse((string)row.Attribute("r") ?? "0", CultureInfo.InvariantCulture);
                    if (number < firstRow) continue;
                    var cells = new SortedDictionary<int, XlsxCell>();
                    foreach (var cell in row.Elements(SheetNs + "c"))
                    {
                        string address = (string)cell.Attribute("r") ?? throw new FormatException("XLSX 셀 주소가 없습니다.");
                        int column = ColumnIndex(address);
                        int style = (int?)cell.Attribute("s") ?? 0;
                        var fill = style >= 0 && style < fills.Length ? fills[style] : XlsxCellFill.None;
                        cells.Add(column, new XlsxCell(Value(cell, strings), fill));
                    }
                    rows.Add(new XlsxRow(number, cells));
                }
                return rows;
            }
        }
        /// <summary>셀 스타일별 채우기 색을 읽습니다.</summary>
        /// <param name="zip">XLSX 압축 파일입니다.</param>
        /// <returns>스타일 인덱스로 조회하는 인식된 색 목록입니다.</returns>
        private static XlsxCellFill[] ReadCellFills(ZipArchive zip)
        {
            var entry = zip.GetEntry("xl/styles.xml");
            if (entry == null) return Array.Empty<XlsxCellFill>();
            var styles = ReadXml(entry).Root;
            if (styles == null) return Array.Empty<XlsxCellFill>();
            var fills = styles.Element(SheetNs + "fills")?.Elements(SheetNs + "fill")
                .Select(fill => ReadFill(fill.Element(SheetNs + "patternFill")?.Element(SheetNs + "fgColor"))).ToArray();
            if (fills == null) return Array.Empty<XlsxCellFill>();
            return styles.Element(SheetNs + "cellXfs")?.Elements(SheetNs + "xf").Select(style =>
            {
                int id = (int?)style.Attribute("fillId") ?? 0;
                return id >= 0 && id < fills.Length ? fills[id] : XlsxCellFill.None;
            }).ToArray() ?? Array.Empty<XlsxCellFill>();
        }

        /// <summary>표 데이터에서 쓰는 RGB 또는 인덱스 색을 해석합니다.</summary>
        /// <param name="color">XLSX 스타일의 전경색입니다.</param>
        /// <returns>헤더 색 또는 노란 TID 표시입니다.</returns>
        private static XlsxCellFill ReadFill(XElement color)
        {
            string rgb = (string)color?.Attribute("rgb");
            if ((rgb?.Length == 6 || rgb?.Length == 8) &&
                int.TryParse(rgb.Substring(rgb.Length - 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int value))
            {
                int r = value >> 16, g = (value >> 8) & 255, b = value & 255;
                if (r > 200 && g > 200 && b < 80) return XlsxCellFill.Yellow;
                if (r > 180 && g < 100 && b > 180) return XlsxCellFill.Magenta;
                if (r > 200 && g < 80 && b < 80) return XlsxCellFill.Red;
            }
            return ((int?)color?.Attribute("indexed")) switch
            {
                2 or 10 => XlsxCellFill.Red,
                5 or 13 => XlsxCellFill.Yellow,
                6 or 14 => XlsxCellFill.Magenta,
                _ => XlsxCellFill.None
            };
        }

        /// <summary>공유 문자열이나 저장값으로 셀을 읽습니다.</summary>
        /// <param name="cell">XML 셀 요소입니다.</param>
        /// <param name="shared">공유 문자열 목록입니다.</param>
        /// <returns>셀의 값입니다.</returns>
        private static string Value(XElement cell, List<string> shared)
        {
            string type = (string)cell.Attribute("t") ?? "";
            var cached = cell.Element(SheetNs + "v");
            string value = cached?.Value ?? "";
            string address = (string)cell.Attribute("r");
            if (cell.Element(SheetNs + "f") != null && (cached == null || (value.Length == 0 && type != "str")))
                throw new FormatException($"셀 {address}의 수식 결과가 저장되지 않았습니다. 엑셀에서 다시 계산해 저장해 주세요.");
            if (type == "e") throw new FormatException($"셀 {address}의 계산 결과에 오류가 있습니다. {value}");
            if (type == "inlineStr") return string.Concat(cell.Descendants(SheetNs + "t").Select(t => t.Value));
            if (type != "s") return value;
            int index = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            if (index < 0 || index >= shared.Count) throw new FormatException("Shared string index is out of range.");
            return shared[index];
        }
        /// <summary>셀 주소를 열 인덱스로 변환합니다.</summary>
        /// <param name="address">A1 형태의 엑셀 셀 주소입니다.</param>
        /// <returns>열 인덱스입니다.</returns>
        private static int ColumnIndex(string address)
        {
            int value = 0, count = 0;
            foreach (char ch in address)
            {
                if (ch < 'A' || ch > 'Z') break;
                value = checked(value * 26 + ch - 'A' + 1); ++count;
            }
            if (count == 0 || value > 16384) throw new FormatException($"Invalid cell address: {address}.");
            return value - 1;
        }
        /// <summary>엑셀 내부의 시트 경로를 해석합니다.</summary>
        /// <param name="target">워크북 관계 대상입니다.</param>
        /// <returns>압축 내부 경로입니다.</returns>
        private static string ResolvePart(string target)
        {
            var parts = new List<string>();
            foreach (string part in (target.StartsWith("/") ? target.TrimStart('/') : "xl/" + target).Replace('\\', '/').Split('/'))
            {
                if (part == "." || part == "") continue;
                if (part == "..") { if (parts.Count == 0) throw new FormatException("Invalid relationship path."); parts.RemoveAt(parts.Count - 1); }
                else parts.Add(part);
            }
            return string.Join("/", parts);
        }
        /// <summary>필수 내부 파트를 찾습니다.</summary>
        /// <param name="archive">엑셀의 ZIP 컨테이너입니다.</param>
        /// <param name="path">읽을 파트 경로입니다.</param>
        /// <returns>찾은 파트입니다.</returns>
        private static ZipArchiveEntry Required(ZipArchive archive, string path) =>
            archive.GetEntry(path) ?? throw new FormatException($"Workbook part missing: {path}.");
        /// <summary>압축 파일에서 XML 파트를 읽습니다.</summary>
        /// <param name="entry">XML 파트입니다.</param>
        /// <returns>XML 문서입니다.</returns>
        private static XDocument ReadXml(ZipArchiveEntry entry)
        {
            using (Stream stream = entry.Open())
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                return XDocument.Load(reader);
        }
    }
}
