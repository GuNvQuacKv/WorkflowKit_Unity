using TMPro;
using UnityEngine;

namespace WorkflowKit.Strings
{
    /// <summary>게임 값이 달라질 때 호출받아 화면에 문자열을 표시합니다.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("WorkflowKit/UI String Key")]
    public sealed class UIStringKey : MonoBehaviour
    {
        [SerializeField] private TMP_Text target;
        [SerializeField] private string formatKey;
        [SerializeField] private LocalizedTextPresentation presentation;
        private LanguageManager language;
        private LanguageManager subscribed;
        private TextArgNode currentNode;
        private string currentRaw;

        public TMP_Text Target => target != null ? target : GetComponent<TMP_Text>();
        public string FormatKey => formatKey;

        /// <summary>같은 GameObject의 TMP를 기본 대상으로 사용합니다.</summary>
        private void Reset() => target = GetComponent<TMP_Text>();

        /// <summary>초기화 때 렌더링 대상을 찾습니다.</summary>
        private void Awake()
        {
            if (target == null) target = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            LanguageManager.DefaultChanged += OnDefaultChanged;
            Attach(language ?? LanguageManager.Default);
        }

        private void OnDisable()
        {
            LanguageManager.DefaultChanged -= OnDefaultChanged;
            Attach(null);
        }

        /// <summary>기본 World 외 범위의 언어 매니저를 연결합니다.</summary>
        /// <param name="manager">호출 시 조회할 매니저입니다. null이면 기본 World를 사용합니다.</param>
        public void Bind(LanguageManager manager)
        {
            language = manager;
            if (isActiveAndEnabled) Attach(language ?? LanguageManager.Default);
        }

        /// <summary>프로젝트의 토큰·폰트 표현을 바꾸고 현재 내용을 갱신합니다.</summary>
        public void BindPresentation(LocalizedTextPresentation value)
        {
            presentation = value;
            if (!Refresh()) presentation?.ApplyTo(Target, language ?? LanguageManager.Default);
        }

        /// <summary>이미 준비한 내용을 TMP에 표시합니다.</summary>
        /// <param name="value">표시할 문자열입니다.</param>
        /// <returns>TMP 대상을 찾아 표시했으면 참입니다.</returns>
        public bool SetTextSmart(string value)
        {
            currentNode = null;
            currentRaw = value ?? string.Empty;
            return Refresh();
        }

        /// <summary>이전에 표시한 동적 내용을 비웁니다.</summary>
        public bool SetTextSmart() => SetTextSmart(string.Empty);

        private bool WriteText(string value)
        {
            var label = Target;
            if (label == null) return false;
            value ??= "";
            presentation?.ApplyTo(label, language ?? LanguageManager.Default);
            if (label.text != value) label.text = value;
            return true;
        }

        /// <summary>문구 키와 인자를 호출 시점의 언어로 표시합니다.</summary>
        /// <param name="key">찾을 문자열 키입니다.</param>
        /// <param name="arguments">프로젝트에서 넘겨 준 동적 인자입니다.</param>
        /// <returns>포맷을 읽고 텍스트를 적용했으면 참입니다.</returns>
        public bool SetTextSmart(StringKey key, params TextArg[] arguments)
        {
            return SetTextSmart(TextArgNode.Format(TextArg.Key(key), arguments));
        }

        /// <summary>중첩 문자열을 최대 다섯 단계까지 해석해 표시합니다.</summary>
        /// <param name="node">이 호출에 사용할 런타임 문자열 노드입니다.</param>
        /// <returns>해석과 표시가 모두 완료됐으면 참입니다.</returns>
        public bool SetTextSmart(TextArgNode node)
        {
            if (node == null) return false;
            currentNode = node;
            currentRaw = null;
            return Refresh();
        }

        /// <summary>프리팹에 기록한 포맷 키에 현재 게임 값을 넣습니다.</summary>
        /// <param name="arguments">포맷에 적용할 동적 인자입니다.</param>
        /// <returns>문자열을 해석하고 표시했으면 참입니다.</returns>
        public bool SetFormatArgs(params TextArg[] arguments) =>
            !string.IsNullOrWhiteSpace(formatKey) && SetTextSmart(new StringKey(formatKey), arguments);

        /// <summary>마지막으로 지정한 번역 조합을 현재 언어로 다시 표시합니다.</summary>
        public bool Refresh()
        {
            var manager = language ?? LanguageManager.Default;
            if (currentNode != null)
                return currentNode.TryResolve(manager, presentation, out string value) && WriteText(value);
            if (currentRaw == null) return false;
            return WriteText(presentation?.ProcessText(currentRaw, manager) ?? currentRaw);
        }

        private void OnDefaultChanged(LanguageManager manager)
        {
            if (language == null) Attach(manager);
        }

        private void Attach(LanguageManager manager)
        {
            if (subscribed != null) subscribed.LanguageChanged -= OnLanguageChanged;
            subscribed = manager;
            if (subscribed == null) return;
            subscribed.LanguageChanged += OnLanguageChanged;
            Refresh();
        }

        private void OnLanguageChanged() => Refresh();
    }
}
