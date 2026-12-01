using WorkflowKit.Core;

namespace WorkflowKit.Pooling
{
    public sealed class PoolingModule : IFrameworkModule
    {
        /// <summary>월드에서 사용할 ECS 풀을 등록합니다.</summary>
        /// <param name="context">풀과 풀의 수명을 소유할 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            context.Services.Register(new EntityPool(context.World), true);
        }
    }
}
