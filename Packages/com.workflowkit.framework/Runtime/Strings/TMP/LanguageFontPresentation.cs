using System;
using TMPro;
using UnityEngine;

namespace WorkflowKit.Strings
{
    [Serializable]
    public sealed class LanguageFontEntry
    {
        public string language;
        public TMP_FontAsset font;
        public TMP_SpriteAsset sprites;
    }

    /// <summary>언어에 따라 TMP 폰트와 스프라이트 에셋을 선택합니다.</summary>
    [CreateAssetMenu(menuName = "WorkflowKit/Strings/Language Font Presentation", fileName = "LanguageFontPresentation")]
    public class LanguageFontPresentation : LocalizedTextPresentation
    {
        [SerializeField] private TMP_FontAsset fallbackFont;
        [SerializeField] private TMP_SpriteAsset fallbackSprites;
        [SerializeField] private LanguageFontEntry[] languages = Array.Empty<LanguageFontEntry>();

        public override void ApplyTo(TMP_Text target, LanguageManager language)
        {
            if (target == null) return;
            TMP_FontAsset font = fallbackFont;
            TMP_SpriteAsset sprites = fallbackSprites;
            string code = language?.CurrentLanguage;
            foreach (var entry in languages ?? Array.Empty<LanguageFontEntry>())
            {
                if (entry == null || !StringLanguageCode.TryNormalize(entry.language, out var normalized) || normalized != code) continue;
                if (entry.font != null) font = entry.font;
                if (entry.sprites != null) sprites = entry.sprites;
                break;
            }
            if (font != null && target.font != font) target.font = font;
            if (sprites != null && target.spriteAsset != sprites) target.spriteAsset = sprites;
        }
    }
}
