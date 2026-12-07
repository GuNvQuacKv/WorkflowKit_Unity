using UnityEngine.UI;
using WorkflowKit.UI;

namespace WorkflowKit.Tests
{
    public sealed class TestInteractionGate : UIInteractionGate
    {
        public bool Allowed = true;
        public override bool AllowsInteraction(Selectable selectable) => Allowed;
    }
}
