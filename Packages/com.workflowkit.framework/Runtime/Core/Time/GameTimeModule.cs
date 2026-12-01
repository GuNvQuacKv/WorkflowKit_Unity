namespace WorkflowKit.Core
{
    /// <summary>앱 수명으로 유지되는 ECS 게임 시간을 등록합니다.</summary>
    public sealed class GameTimeModule : IFrameworkModule
    {
        /// <summary>초기 시간이 0인 시계와 프레임 누적 시스템을 월드에 연결합니다.</summary>
        /// <param name="context">앱의 시계와 엔티티를 소유하는 범위입니다.</param>
        public void Register(ModuleContext context)
        {
            var entity = context.Entities.Create(typeof(GameTimeComponent));
            context.Services.Register(new GameClock(context.World, entity));
            context.AddSystem<GameTimeSystem>(FrameworkPhase.Receive);
        }
    }
}
