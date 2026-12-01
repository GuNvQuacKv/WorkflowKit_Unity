using System;
using WorkflowKit.Core;

namespace WorkflowKit.Scene
{
    public sealed class SceneModule : IFrameworkModule
    {
        private readonly ISceneLoader loader;
        private readonly BaseSceneEntity[] entities;

        /// <summary>프로젝트가 지정한 로더나 기본 Unity 로더를 사용합니다.</summary>
        /// <param name="loader">사용할 씬 로더입니다.</param>
        /// <param name="entities">씬 에셋 경로에 등록할 씬 데이터와 모듈 규칙입니다.</param>
        public SceneModule(ISceneLoader loader = null, params BaseSceneEntity[] entities)
        {
            this.loader = loader ?? new UnitySceneLoader();
            this.entities = (BaseSceneEntity[])(entities ?? throw new ArgumentNullException(nameof(entities))).Clone();
            foreach (var entity in this.entities)
                if (entity == null) throw new ArgumentException("씬 정책을 확인해 주세요.", nameof(entities));
        }

        /// <summary>씬 매니저를 등록하고 로드 요청과 진행 상태를 연결합니다.</summary>
        /// <param name="context">씬 요청이 저장될 ECS 월드 문맥입니다.</param>
        public void Register(ModuleContext context)
        {
            var manager = context.World.EntityManager;
            var state = context.Entities.Create(typeof(SceneManagerComponent), typeof(SceneOverrideBufferElement));
            manager.SetComponentData(state, new SceneManagerComponent { ActivePreparation = ScenePreparationStatus.Ready });
            var scenes = new SceneLoadManager(manager, loader, state, entities);
            context.Services.Register(scenes);
            context.AddTick(FrameworkPhase.Receive, scenes.Update);
            scenes.Requests = context.AddQueue<SceneRequestBufferElement>(FrameworkPhase.Receive, scenes.Load);
        }
    }
}
