using System;
using System.Collections.Generic;
using System.Linq;

namespace WorkflowKit.Data.Editor
{
    internal sealed class XlsxDataWorkbook
    {
        internal readonly struct Column
        {
            public readonly int Index;
            public readonly string Name;
            public readonly string Declaration;

            /// <summary>같은 열의 자료형과 필드 이름을 연결합니다.</summary>
            /// <param name="index">0부터 시작하는 시트의 열입니다.</param>
            /// <param name="name">C# 행 필드 이름입니다.</param>
            /// <param name="declaration">엑셀에서 선언한 자료형입니다.</param>
            public Column(int index, string name, string declaration) { Index = index; Name = name; Declaration = declaration; }
        }

        public readonly Column[] Columns;
        public readonly XlsxRow[] Rows;

        /// <summary>검사한 스키마와 파싱할 데이터 행을 보관합니다.</summary>
        /// <param name="columns">자료형과 이름을 연결한 열입니다.</param>
        /// <param name="rows">TID 기준으로 선별한 행입니다.</param>
        private XlsxDataWorkbook(Column[] columns, XlsxRow[] rows) { Columns = columns; Rows = rows; }

        /// <summary>워크북에서 TID 헤더와 자료형 행을 찾고 가져올 행을 선별합니다.</summary>
        /// <param name="profile">시트, 문자열 열과 노란 TID 행 정책을 지정한 프로필입니다.</param>
        /// <returns>코드 생성과 에셋 임포트가 함께 사용하는 워크북입니다.</returns>
        public static XlsxDataWorkbook Read(XlsxDataImportProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            using var stream = profile.OpenWorkbook();
            var rows = new XlsxTableReader(profile.sheetName).ReadRows(stream);
            var header = rows.FirstOrDefault(row => row.Cells.Any(cell => cell.Value.Text.Trim() == "TID"));
            if (header == null) throw new FormatException("컬럼명 행에 TID 열이 필요합니다.");
            var tidHeaders = header.Cells.Where(cell => cell.Value.Text.Trim() == "TID").ToArray();
            if (tidHeaders.Length != 1) throw new FormatException($"행 {header.Number}에 TID 헤더가 중복됐습니다.");
            int tidColumn = tidHeaders[0].Key;

            var types = rows.LastOrDefault(row => row.Number < header.Number && row[tidColumn].Text.Trim() == "int" &&
                row.Cells.Values.Any(cell => cell.Fill == XlsxCellFill.Red))
                ?? rows.FirstOrDefault(row => row.Number == header.Number - 1 && row[tidColumn].Text.Trim() == "int");
            if (types == null) throw new FormatException($"행 {header.Number}의 TID 위 자료형 행에 int를 지정해 주세요.");

            var columns = new List<Column>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var cell in header.Cells)
            {
                string name = cell.Value.Text.Trim();
                string declaration = types[cell.Key].Text.Trim();
                if (name.Length == 0 && declaration.Length == 0) continue;
                // 자료형이 없는 열은 엑셀 작성용 메모입니다.
                if (declaration.Length == 0) continue;
                if (name.Length == 0 || !names.Add(name))
                    throw new FormatException($"행 {header.Number}의 열 {cell.Key + 1}에 빈 이름 또는 중복 컬럼이 있습니다.");
                if (declaration == "string" && !profile.includeStringColumns) continue;
                columns.Add(new Column(cell.Key, name, declaration));
            }

            var data = rows.Where(row => row.Number > header.Number &&
                (profile.requireYellowTid ? row[tidColumn].Fill == XlsxCellFill.Yellow
                    : !string.IsNullOrWhiteSpace(row[tidColumn].Text))).ToArray();
            if (data.Length == 0 && rows.Any(row => row.Number > header.Number && row[tidColumn].Text.Trim().Length != 0))
                throw new FormatException("선택할 데이터 행이 없습니다. 노란 TID 셀 또는 프로필의 행 선택 설정을 확인해 주세요.");
            return new XlsxDataWorkbook(columns.ToArray(), data);
        }
    }
}
