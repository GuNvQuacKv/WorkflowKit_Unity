using System;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace WorkflowKit.Strings
{
    /// <summary>문자열 키를 TMP 화면에 연결하고 언어가 바뀔 때 다시 표시합니다.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("WorkflowKit/UI Const String")]
    public sealed class UIConstString : MonoBehaviour
    {
        [SerializeField] private string key;
        [SerializeField] private TMP_Text target;
        [SerializeField] private string[] formatArguments = Array.Empty<string>();
        private LanguageManager explicitManager;
        private LanguageManager manager;
        private object[] arguments;

        public string Key => key;
        public TMP_Text Target => target != null ? target : GetComponent<TMP_Text>();

        /// <summary>같은 GameObject의 TMP 컴포넌트를 기본 대상으로 연결합니다.</summary>
        private void Reset() => target = GetComponent<TMP_Text>();

        /// <summary>활성화 시 언어 매니저를 구독하고 표시 문구를 읽습니다.</summary>
        private void OnEnable()
        {
            if (target == null) target = GetComponent<TMP_Text>();
            LanguageManager.DefaultChanged += SetDefault;
            Attach(explicitManager ?? LanguageManager.Default);
        }

        /// <summary>비활성화된 뷰를 언어 이벤트에서 분리합니다.</summary>
        private void OnDisable()
        {
            LanguageManager.DefaultChanged -= SetDefault;
            Attach(null);
        }

        /// <summary>대체 World나 씬 범위가 제공한 언어 매니저를 연결합니다.</summary>
        /// <param name="local">사용할 매니저입니다. null이면 기본 World의 매니저를 사용합니다.</param>
        public void Bind(LanguageManager local)
        {
            explicitManager = local;
            if (isActiveAndEnabled) Attach(explicitManager ?? LanguageManager.Default);
        }

        /// <summary>표시할 문자열 키를 변경합니다.</summary>
        /// <param name="value">표시할 키입니다.</param>
        public void SetKey(string value)
        {
            key = value;
            Refresh();
        }

        /// <summary>문구에 적용할 표시 인자를 변경합니다.</summary>
        /// <param name="values">문구의 포맷 자리표시에 들어갈 값입니다.</param>
        public void SetArguments(params object[] values)
        {
            arguments = values;
            Refresh();
        }

        /// <summary>실제 문구가 바뀐 경우에 TMP 텍스트를 갱신합니다.</summary>
        public void Refresh()
        {
            if (manager == null || target == null || !manager.TryGet(key, out string value)) return;
            var current = arguments ?? formatArguments ?? Array.Empty<object>();
            try
            {
                if (current.Length > 0) value = string.Format(CultureInfo.InvariantCulture, value, current);
                if (target.text != value) target.text = value;
            }
            catch (FormatException error) { Debug.LogWarning($"문자열 포맷을 확인해 주세요. {key}\n{error.Message}", this); }
        }

        /// <summary>기본 World의 새 매니저를 적용합니다.</summary>
        /// <param name="current">기본 World에 등록한 매니저입니다.</param>
        private void SetDefault(LanguageManager current)
        {
            if (explicitManager == null) Attach(current);
        }

        /// <summary>기존 구독을 해제하고 새 매니저의 변경을 구독합니다.</summary>
        /// <param name="current">변경 후의 매니저입니다.</param>
        private void Attach(LanguageManager current)
        {
            if (manager != null) manager.LanguageChanged -= Refresh;
            manager = current;
            if (manager == null) return;
            manager.LanguageChanged += Refresh;
            Refresh();
        }
    }
}
