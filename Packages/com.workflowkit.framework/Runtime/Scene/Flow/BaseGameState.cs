namespace WorkflowKit.Scene
{
    /// <summary>프로젝트가 앱 상태별 메인 스레드 동작을 정의하는 기반입니다.</summary>
    public abstract class BaseGameState
    {
        /// <summary>상태가 처음 활성화되면 한 번 실행합니다.</summary>
        /// <param name="state">진입한 앱 상태입니다.</param>
        /// <param name="flow">앱 서비스와 전환을 조회하거나 요청할 흐름입니다.</param>
        public virtual void Enter(GameState state, GameFlow flow) { }

        /// <summary>활성 상태에서 ECS Simulation 그룹이 매 프레임 실행합니다.</summary>
        /// <param name="state">현재 활성화된 앱 상태입니다.</param>
        /// <param name="flow">앱 서비스와 전환을 조회하거나 요청할 흐름입니다.</param>
        /// <param name="deltaTime">현재 프레임의 경과 초입니다.</param>
        public virtual void Update(GameState state, GameFlow flow, float deltaTime) { }

        /// <summary>활성 상태에서 ECS LateSimulation 그룹이 매 프레임 실행합니다.</summary>
        /// <param name="state">현재 활성화된 앱 상태입니다.</param>
        /// <param name="flow">앱 서비스와 전환을 조회하거나 요청할 흐름입니다.</param>
        /// <param name="deltaTime">현재 프레임의 경과 초입니다.</param>
        public virtual void LateUpdate(GameState state, GameFlow flow, float deltaTime) { }

        /// <summary>다음 상태로 전환을 확정했거나 앱 흐름이 종료될 때 한 번 실행합니다.</summary>
        /// <param name="state">종료되는 앱 상태입니다.</param>
        /// <param name="flow">앱 서비스에 접근할 흐름입니다.</param>
        public virtual void Exit(GameState state, GameFlow flow) { }
    }

    /// <summary>프로젝트의 Unity 씬과 상태별 동작을 앱 상태에 연결합니다.</summary>
    public readonly struct GameStateBinding
    {
        public GameState State { get; }
        public string Scene => Definition.Path;
        public SceneDefinition Definition { get; }
        public BaseGameState Handler { get; }

        /// <summary>공통 앱 상태에 프로젝트의 씬과 선택적 동작을 지정합니다.</summary>
        /// <param name="state">연결할 앱 상태입니다.</param>
        /// <param name="scene">Unity 씬 이름 또는 경로입니다. Boot는 시작 씬을 사용합니다.</param>
        /// <param name="handler">해당 상태의 진입, 반복 갱신과 종료를 처리할 객체입니다.</param>
        public GameStateBinding(GameState state, string scene = null, BaseGameState handler = null)
            : this(state, new SceneDefinition(scene), handler) { }

        /// <summary>앱 상태와 씬 엔티티가 선언한 로드 데이터를 연결합니다.</summary>
        /// <param name="state">연결할 앱 상태입니다.</param>
        /// <param name="definition">연결할 Unity 씬 데이터와 수명 정책입니다.</param>
        /// <param name="handler">상태의 단계별 처리를 담당할 객체입니다.</param>
        public GameStateBinding(GameState state, SceneDefinition definition, BaseGameState handler = null)
        {
            State = state;
            Definition = definition;
            Handler = handler;
        }
    }
}
