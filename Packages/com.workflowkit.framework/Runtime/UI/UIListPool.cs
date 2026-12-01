using System;
using System.Collections.Generic;

namespace WorkflowKit.UI
{
    /// <summary>목록 전체 데이터에서 현재 표시할 줄만 뷰에 연결합니다.</summary>
    /// <typeparam name="TView">재사용할 UI 행의 타입입니다.</typeparam>
    public sealed class UIListPool<TView> where TView : class
    {
        private readonly Func<TView> create;
        private readonly Action<TView, bool> show;
        private readonly List<TView> rows = new();
        private int visibleCount;
        public int AllocatedCount => rows.Count;

        /// <summary>행 생성과 가시성 변경 함수를 연결합니다.</summary>
        /// <param name="create">뷰가 더 필요할 때 새 행을 만드는 함수입니다.</param>
        /// <param name="show">뷰의 활성 여부를 바꾸는 함수입니다.</param>
        public UIListPool(Func<TView> create, Action<TView, bool> show)
        {
            this.create = create ?? throw new ArgumentNullException(nameof(create));
            this.show = show ?? throw new ArgumentNullException(nameof(show));
        }

        /// <summary>보이는 구간의 데이터만 이미 만든 행에 다시 연결합니다.</summary>
        /// <param name="firstIndex">표시할 첫 데이터의 인덱스입니다.</param>
        /// <param name="count">표시할 행의 개수입니다.</param>
        /// <param name="bind">뷰와 전체 목록 인덱스를 연결하는 함수입니다.</param>
        public void BindRange(int firstIndex, int count, Action<TView, int> bind)
        {
            if (firstIndex < 0) throw new ArgumentOutOfRangeException(nameof(firstIndex));
            if (count < 0 || count > int.MaxValue - firstIndex) throw new ArgumentOutOfRangeException(nameof(count));
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            while (rows.Count < count) rows.Add(create());
            for (int i = 0; i < count; i++)
            {
                bind(rows[i], firstIndex + i);
                if (i >= visibleCount) show(rows[i], true);
            }

            for (int i = count; i < visibleCount; i++) show(rows[i], false);
            visibleCount = count;
        }
    }
}
