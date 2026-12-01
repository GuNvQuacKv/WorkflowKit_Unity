using WorkflowKit.Object;

namespace WorkflowKit.Object.Tests
{
    public sealed class TestObjectBase : ObjectBase
    {
        public int BoundCount { get; private set; }
        public int ReleasedCount { get; private set; }
        protected override void OnBound() => BoundCount++;
        protected override void OnReleased() => ReleasedCount++;
    }
}
