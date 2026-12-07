using TMPro;
using UnityEngine;

namespace WorkflowKit.Strings
{
    /// <summary>프로젝트별 토큰과 언어별 TMP 표현을 연결하는 선택적 에셋입니다.</summary>
    public abstract class LocalizedTextPresentation : ScriptableObject, ITextProcessor
    {
        public virtual string PrepareFormat(string template, LanguageManager language) => template;
        public virtual string ProcessText(string value, LanguageManager language) => value;
        public virtual void ApplyTo(TMP_Text target, LanguageManager language) { }
    }
}
