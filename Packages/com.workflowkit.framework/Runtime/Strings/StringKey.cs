using System;

namespace WorkflowKit.Strings
{
    /// <summary>전역 문자열 키 또는 표·TID·필드 조합으로 문구를 지정합니다.</summary>
    public readonly struct StringKey
    {
        internal readonly string Name;
        internal readonly string Table;
        internal readonly int Tid;
        internal readonly string Field;

        /// <summary>워크북에서 정한 전역 키를 지정합니다.</summary>
        /// <param name="name">KEY 또는 KEY_필드 값입니다.</param>
        public StringKey(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("문자열 키를 지정해 주세요.", nameof(name));
            Name = name;
            Table = null;
            Tid = 0;
            Field = null;
        }

        /// <summary>워크북 이름과 TID에 연결된 문구 필드를 지정합니다.</summary>
        /// <param name="table">문자열 워크북 이름입니다.</param>
        /// <param name="tid">워크북에 기록된 TID입니다.</param>
        /// <param name="field">STR, NAME, EXPLAIN 같은 필드입니다.</param>
        public StringKey(string table, int tid, string field = "STR")
        {
            if (string.IsNullOrWhiteSpace(table)) throw new ArgumentException("문자열 표 이름을 지정해 주세요.", nameof(table));
            if (tid < 0) throw new ArgumentOutOfRangeException(nameof(tid));
            if (string.IsNullOrWhiteSpace(field)) throw new ArgumentException("문자열 필드를 지정해 주세요.", nameof(field));
            Name = null;
            Table = table;
            Tid = tid;
            Field = field.Trim().ToUpperInvariant();
        }
    }
}
