namespace WorkflowKit.Core
{
    /// <summary>입력 수신부터 화면 반영까지의 실행 단계입니다.</summary>
    public enum FrameworkPhase { Receive, Plan, Move, Resolve, Present }

    /// <summary>프로젝트가 선택해서 등록하는 공통 기능 단위입니다.</summary>
    public interface IFrameworkModule
    {
        /// <summary>모듈에 필요한 서비스와 시스템을 등록합니다.</summary>
        /// <param name="context">현재 월드의 등록 문맥입니다.</param>
        void Register(ModuleContext context);
    }
}
