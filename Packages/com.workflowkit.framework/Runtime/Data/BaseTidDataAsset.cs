using System;
using System.Collections.Generic;
using UnityEngine;

namespace WorkflowKit.Data
{
    /// <summary>워크북의 정수 TID를 런타임 조회 키로 제공하는 행입니다.</summary>
    public interface ITidDataRow { int Tid { get; } }

    /// <summary>서로 다른 행 타입을 사용하는 TID 데이터 에셋의 공용 기반입니다.</summary>
    public abstract class BaseTidDataAsset : ScriptableObject
    {
        public abstract Type RowType { get; }
        public abstract int Count { get; }

        /// <summary>임포트가 완료된 행으로 직렬화 데이터를 교체합니다.</summary>
        /// <param name="rows">이 에셋의 행 타입과 고유한 TID를 가진 데이터입니다.</param>
        public abstract void SetRows(IReadOnlyList<ITidDataRow> rows);
    }

    /// <summary>생성한 C# 행 타입으로 데이터를 직렬화하고 TID로 인덱싱합니다.</summary>
    /// <typeparam name="TRow">임포트한 워크북의 C# 행 타입입니다.</typeparam>
    public abstract class BaseTidDataAsset<TRow> : BaseTidDataAsset where TRow : class, ITidDataRow
    {
        [SerializeField] private List<TRow> dataList = new();
        [NonSerialized] private Dictionary<int, TRow> byTid;

        public override Type RowType => typeof(TRow);
        public override int Count => dataList.Count;
        public IReadOnlyList<TRow> Rows => dataList.AsReadOnly();

        /// <summary>타입과 TID를 검증한 뒤 데이터를 교체합니다.</summary>
        /// <param name="rows">파서가 만든 직렬화 가능 행입니다.</param>
        public sealed override void SetRows(IReadOnlyList<ITidDataRow> rows)
        {
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            var nextRows = new List<TRow>(rows.Count);
            var nextIndex = new Dictionary<int, TRow>(rows.Count);
            foreach (var row in rows)
            {
                if (row is not TRow item || item.Tid < 0 || !nextIndex.TryAdd(item.Tid, item))
                    throw new ArgumentException("행 타입, TID 값 또는 TID 중복을 확인해 주세요.", nameof(rows));
                nextRows.Add(item);
            }
            dataList = nextRows;
            byTid = nextIndex;
        }

        /// <summary>숫자 TID로 데이터 행을 찾습니다.</summary>
        /// <param name="tid">워크북의 TID입니다.</param>
        /// <param name="row">찾은 자료입니다.</param>
        /// <returns>해당 TID가 존재하면 참입니다.</returns>
        public bool TryGetByTid(int tid, out TRow row)
        {
            if (byTid == null)
            {
                byTid = new Dictionary<int, TRow>(dataList.Count);
                foreach (var item in dataList) byTid.Add(item.Tid, item);
            }
            return byTid.TryGetValue(tid, out row);
        }

        /// <summary>에셋이 갱신되면 다음 조회에서 TID 인덱스를 다시 만듭니다.</summary>
        protected virtual void OnValidate() => byTid = null;
    }
}
