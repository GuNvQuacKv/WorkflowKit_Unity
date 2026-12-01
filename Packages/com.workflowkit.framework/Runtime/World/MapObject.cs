namespace WorkflowKit.World
{
    /// <summary>문과 장치 등 맵 프리팹의 공통 오브젝트입니다.</summary>
    public class MapObject : WorldObject
    {
        public override WorldObjectKind Kind => WorldObjectKind.MapObject;
    }
}
