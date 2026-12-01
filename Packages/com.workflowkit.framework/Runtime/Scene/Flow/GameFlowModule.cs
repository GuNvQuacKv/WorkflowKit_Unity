using System;
using System.Collections.Generic;
using Unity.Entities;
using WorkflowKit.Core;

namespace WorkflowKit.Scene
{
    /// <summary>부팅부터 인게임까지 공통 FSM을 앱 범위에 등록합니다.</summary>
    public sealed class GameFlowModule : IFrameworkModule
    {
        private readonly Dictionary<GameState, GameStateBinding> bindings = new();

        /// <summary>공통 상태에 연결할 프로젝트 씬과 콜백을 받습니다.</summary>
        /// <param name="bindings">상태별 씬 이름 또는 경로와 콜백 바인딩입니다.</param>
        public GameFlowModule(params GameStateBinding[] bindings)
        {
            if (bindings == null) throw new ArgumentNullException(nameof(bindings));
            foreach (var binding in bindings)
            {
                if (!this.bindings.TryAdd(binding.State, binding))
                    throw new ArgumentException($"앱 상태가 중복 설정되었습니다. {binding.State}", nameof(bindings));
            }
        }

        /// <summary>앱 상태, 전환 규칙, ECS 시스템과 씬 로드 연결을 구성합니다.</summary>
        /// <param name="context">씬 모듈이 먼저 등록된 앱 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            var sceneManager = context.Services.Get<SceneLoadManager>();
            var entity = context.Entities.Create(
                typeof(GameFlowStateComponent), typeof(GameFlowLoadResultComponent), typeof(SceneLoadStateComponent),
                typeof(GameFlowTransitionBufferElement), typeof(GameFlowEdgeBufferElement));
            var manager = context.World.EntityManager;
            manager.SetComponentData(entity, new GameFlowStateComponent { Current = GameState.Boot, Target = GameState.Boot });
            var edges = manager.GetBuffer<GameFlowEdgeBufferElement>(entity);
            edges.Add(new GameFlowEdgeBufferElement { From = GameState.Boot, To = GameState.Logo });
            edges.Add(new GameFlowEdgeBufferElement { From = GameState.Logo, To = GameState.Title });
            edges.Add(new GameFlowEdgeBufferElement { From = GameState.Title, To = GameState.Lobby });
            edges.Add(new GameFlowEdgeBufferElement { From = GameState.Lobby, To = GameState.InGame });
            edges.Add(new GameFlowEdgeBufferElement { From = GameState.InGame, To = GameState.Lobby });

            var flow = new GameFlow(context, entity, bindings);
            context.Services.Register(flow, true);
            context.AddSystem<GameFlowSystem>(FrameworkPhase.Receive);
            var sceneBridge = new GameFlowSceneBridge(flow, sceneManager, bindings);
            context.AddTick(FrameworkPhase.Receive, sceneBridge.Update);
        }
    }
}
