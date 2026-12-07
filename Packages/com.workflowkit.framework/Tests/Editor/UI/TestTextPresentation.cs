using TMPro;
using WorkflowKit.Strings;

namespace WorkflowKit.Tests
{
    public sealed class TestTextPresentation : LocalizedTextPresentation
    {
        public int Applied;
        public override string PrepareFormat(string template, LanguageManager language) => template.Replace("{icon}", "{{icon}}");
        public override string ProcessText(string value, LanguageManager language) => value.Replace("{icon}", "[icon]");
        public override void ApplyTo(TMP_Text target, LanguageManager language) => Applied++;
    }
}
