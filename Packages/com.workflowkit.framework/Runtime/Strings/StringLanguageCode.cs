using System;
using System.Collections.Generic;

namespace WorkflowKit.Strings
{
    public static class StringLanguageCode
    {
        // IANA의 유효한 두 글자 언어 하위 태그와 중국어 문자 태그입니다.
        private static readonly HashSet<string> Codes = new(
            ("AA AB AE AF AK AM AN AR AS AV AY AZ BA BE BG BI BM BN BO BR BS CA CE CH CO CR CS CU CV CY " +
             "DA DE DV DZ EE EL EN EO ES ET EU FA FF FI FJ FO FR FY GA GD GL GN GU GV HA HE HI HO HR HT HU HY HZ " +
             "IA ID IE IG II IK IO IS IT IU JA JV KA KG KI KJ KK KL KM KN KO KR KS KU KV KW KY LA LB LG LI LN LO LT LU LV " +
             "MG MH MI MK ML MN MO MR MS MT MY NA NB ND NE NG NL NN NO NR NV NY OC OJ OM OR OS PA PI PL PS PT QU " +
             "RM RN RO RU RW SA SC SD SE SG SH SI SK SL SM SN SO SQ SR SS ST SU SV SW TA TE TG TH TI TK TL TN TO TR TS TT " +
             "TW TY UG UK UR UZ VE VI VO WA WO XH YI YO ZA ZH ZU ZH-HANS ZH-HANT").Split(' '),
            StringComparer.Ordinal);

        /// <summary>언어 접미사를 검사하고 Z2 표기와 대소문자를 공용 언어 코드로 통일합니다.</summary>
        /// <param name="input">열 이름에서 분리했거나 언어 설정에서 받은 코드입니다.</param>
        /// <param name="canonical">Asset 파일명과 언어 전환에 사용할 코드입니다.</param>
        /// <returns>지원하는 언어 코드이면 참입니다.</returns>
        public static bool TryNormalize(string input, out string canonical)
        {
            canonical = input?.Trim().ToUpperInvariant() switch
            {
                "KR" => "KO",
                "CHS" => "ZH-HANS",
                "CHT" => "ZH-HANT",
                var code => code
            };
            return canonical != null && Codes.Contains(canonical);
        }

        /// <summary>지원하는 언어 코드를 공용 표기로 변환합니다.</summary>
        /// <param name="input">검사할 언어 코드입니다.</param>
        /// <returns>공용 코드입니다.</returns>
        public static string Normalize(string input) => TryNormalize(input, out string canonical) ? canonical :
            throw new FormatException($"지원하는 언어 코드가 아닙니다. {input}");
    }
}
