using WorkflowKit.UI;

namespace WorkflowKit.Tests
{
    public sealed class TestInteractionEffect : UIInteractionEffect
    {
        public int StateChanges;
        public int Clicks;
        public int Resets;
        public override void ApplyState(UIInteractionState state, bool instant) => StateChanges++;
        public override void PlayClick() => Clicks++;
        public override void ResetEffect() => Resets++;
    }
}
