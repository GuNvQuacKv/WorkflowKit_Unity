using WorkflowKit.Core;

namespace WorkflowKit.Resources
{
    public sealed class ResourcesModule : IFrameworkModule
    {
        private readonly IAssetProvider provider;
        private readonly IAssetInstanceProvider instances;

        /// <summary>프로젝트 에셋 제공자와 선택적 인스턴스 제공자를 연결합니다.</summary>
        /// <param name="provider">원본 에셋 제공자입니다. 생략하면 Unity Resources를 사용합니다.</param>
        /// <param name="instances">프리팹 생성과 해제 제공자입니다. 생략하면 원본 제공자의 인스턴스 기능을 확인합니다.</param>
        public ResourcesModule(IAssetProvider provider = null, IAssetInstanceProvider instances = null)
        {
            this.provider = provider ?? new ResourcesAssetProvider();
            this.instances = instances ?? this.provider as IAssetInstanceProvider;
        }

        /// <summary>월드에 원본 에셋 관리자와 키 기반 리소스 풀을 등록합니다.</summary>
        /// <param name="context">서비스 수명을 소유하는 등록 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            var manager = new ResourceManager(provider);
            context.Services.Register(manager, true);
            context.Services.Register(new ResourcePool(manager, instances), true);
        }
    }
}
