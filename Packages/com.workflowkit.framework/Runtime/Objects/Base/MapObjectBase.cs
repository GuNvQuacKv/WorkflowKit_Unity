namespace WorkflowKit.Objects
{
    /// <summary>프로젝트의 문, 장치 등 맵 오브젝트가 상속하는 기반입니다.</summary>
    public class MapObjectBase : ObjectBase
    {
        public override ObjectKind Kind => ObjectKind.MapObject;
    }
}
