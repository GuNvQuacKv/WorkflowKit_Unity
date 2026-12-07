using System;
using System.Globalization;
using System.Text;

namespace WorkflowKit.Strings
{
    /// <summary>프로젝트의 이름 있는 토큰을 포맷 전후에 처리합니다.</summary>
    public interface ITextProcessor
    {
        string PrepareFormat(string template, LanguageManager language);
        string ProcessText(string value, LanguageManager language);
    }

    /// <summary>런타임 문자열 조합에 사용할 값, 문자열 키 또는 하위 조합입니다.</summary>
    public readonly struct TextArg
    {
        private readonly byte kind;
        private readonly object raw;
        private readonly StringKey key;
        private readonly TextArgNode node;

        private TextArg(byte kind, object raw, StringKey key, TextArgNode node)
        {
            this.kind = kind;
            this.raw = raw;
            this.key = key;
            this.node = node;
        }

        /// <summary>숫자나 문자열 값을 포맷에 넣습니다.</summary>
        /// <param name="value">번역 변환 없이 사용할 원시 값입니다.</param>
        /// <returns>값을 담은 인자입니다.</returns>
        public static TextArg Raw(object value) => new(0, value, default, null);

        /// <summary>호출 시 현재 언어에서 해결할 키를 넣습니다.</summary>
        /// <param name="value">번역을 읽을 문자열 키입니다.</param>
        /// <returns>키를 담은 인자입니다.</returns>
        public static TextArg Key(StringKey value) => new(1, null, value, null);

        /// <summary>조합 결과를 상위 노드의 인자로 사용합니다.</summary>
        /// <param name="value">해석할 하위 조합입니다.</param>
        /// <returns>조합을 참조하는 인자입니다.</returns>
        public static TextArg Sub(TextArgNode value) => new(2, null, default, value ?? throw new ArgumentNullException(nameof(value)));

        /// <summary>인자를 값으로 해석하고 하위 노드라면 깊이를 한 단계 늘립니다.</summary>
        /// <param name="language">조회에 사용할 언어 매니저입니다.</param>
        /// <param name="depth">현재 상위 노드의 깊이입니다.</param>
        /// <param name="value">해석한 포맷 인자입니다.</param>
        /// <returns>인자 해석에 성공하면 참입니다.</returns>
        internal bool TryResolve(LanguageManager language, ITextProcessor processor, int depth, out object value)
        {
            value = raw ?? "";
            if (kind == 0) return true;
            string text = null;
            bool resolved = kind == 1
                ? language != null && language.TryGet(key, out text)
                : node.TryResolve(language, processor, depth + 1, out text);
            if (resolved) value = text;
            return resolved;
        }
    }

    /// <summary>문구에 인자를 넣거나 여러 문구를 연결하는 런타임 전용 노드입니다.</summary>
    public sealed class TextArgNode
    {
        public const int MaxDepth = 5;
        private readonly TextArg template;
        private readonly TextArg[] values;
        private readonly bool concat;

        private TextArgNode(TextArg template, TextArg[] values, bool concat)
        {
            this.template = template;
            this.values = values == null ? Array.Empty<TextArg>() : (TextArg[])values.Clone();
            this.concat = concat;
        }

        /// <summary>번역이나 원시 포맷에 인자를 연결합니다.</summary>
        /// <param name="template">번역 키 또는 포맷 문자열입니다.</param>
        /// <param name="arguments">자리표시자에 사용할 인자입니다.</param>
        /// <returns>호출 시 포맷을 실행할 노드입니다.</returns>
        public static TextArgNode Format(TextArg template, params TextArg[] arguments) => new(template, arguments, false);

        /// <summary>문자열 조각을 순서대로 연결합니다.</summary>
        /// <param name="parts">연결할 원시 값, 키 또는 하위 노드입니다.</param>
        /// <returns>호출 시 조각을 합칠 노드입니다.</returns>
        public static TextArgNode Concat(params TextArg[] parts) => new(default, parts, true);

        /// <summary>루트부터 다섯 단계까지 문자열을 해석합니다.</summary>
        /// <param name="language">현재 언어를 조회할 매니저입니다.</param>
        /// <param name="text">해석한 표시 문자열입니다.</param>
        /// <returns>키, 포맷, 깊이 검증을 모두 통과하면 참입니다.</returns>
        public bool TryResolve(LanguageManager language, out string text) => TryResolve(language, null, out text);

        /// <summary>선택한 토큰 처리기를 사용해 조합을 해석합니다.</summary>
        public bool TryResolve(LanguageManager language, ITextProcessor processor, out string text)
        {
            if (!TryResolve(language, processor, 1, out text)) return false;
            if (processor != null) text = processor.ProcessText(text, language) ?? string.Empty;
            return true;
        }

        /// <summary>현재 노드와 인자를 깊이 한도 안에서 해석합니다.</summary>
        /// <param name="language">현재 언어를 조회할 매니저입니다.</param>
        /// <param name="depth">루트가 1인 현재 깊이입니다.</param>
        /// <param name="text">해석한 문구입니다.</param>
        /// <returns>이 노드로부터 표시 문자열을 만들었으면 참입니다.</returns>
        internal bool TryResolve(LanguageManager language, ITextProcessor processor, int depth, out string text)
        {
            text = null;
            if (depth > MaxDepth) return false;
            if (concat)
            {
                var result = new StringBuilder();
                foreach (var part in values)
                {
                    if (!part.TryResolve(language, processor, depth, out object value)) return false;
                    result.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                }
                text = result.ToString();
                return true;
            }
            if (!template.TryResolve(language, processor, depth, out object format)) return false;
            string pattern = Convert.ToString(format, CultureInfo.InvariantCulture);
            if (values.Length == 0)
            {
                text = pattern;
                return true;
            }
            var arguments = new object[values.Length];
            for (int i = 0; i < values.Length; ++i)
                if (!values[i].TryResolve(language, processor, depth, out arguments[i])) return false;
            try { text = string.Format(CultureInfo.InvariantCulture, processor?.PrepareFormat(pattern, language) ?? pattern, arguments); return true; }
            catch (FormatException) { return false; }
        }
    }
}
