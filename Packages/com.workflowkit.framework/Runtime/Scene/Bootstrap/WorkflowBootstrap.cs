using System;
using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;
using WorkflowKit.Core;
using WorkflowKit.Input;
using WorkflowKit.Object;
using WorkflowKit.Resources;
using WorkflowKit.Scene;
using WorkflowKit.Strings;
using WorkflowKit.UI;

namespace WorkflowKit.Bootstrap
{
    /// <summary>부트스트랩 씬에서 앱 수명의 공통 ECS 서비스들을 초기화합니다.</summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    [AddComponentMenu("WorkflowKit/Workflow Bootstrap")]
    public class WorkflowBootstrap : MonoBehaviour
    {
        [SerializeField] private StringLanguageAsset[] languages = Array.Empty<StringLanguageAsset>();
        [SerializeField] private string initialLanguage = "KO";
        [SerializeField] private string fallbackLanguage = "KO";
        [SerializeField] private BootstrapModuleDefinition[] additionalModules = Array.Empty<BootstrapModuleDefinition>();

        /// <summary>프로젝트가 별도의 씬 정책을 제공할 수 있습니다.</summary>
        protected virtual SceneModule CreateSceneModule() => new SceneModule();

        protected virtual IFrameworkModule CreateResourcesModule() => new ResourcesModule();
        protected virtual IFrameworkModule CreateInputModule() => new InputModule();
        protected virtual IFrameworkModule CreateLanguageModule() =>
            new LanguageModule(languages ?? Array.Empty<StringLanguageAsset>(), initialLanguage, fallbackLanguage);
        protected virtual IFrameworkModule CreateUIModule() => new UIModule();
        protected virtual IFrameworkModule CreateObjectRegistryModule() => new ObjectRegistryModule();

        /// <summary>프로젝트가 추가할 앱 수명 모듈을 만듭니다.</summary>
        protected virtual IEnumerable<IFrameworkModule> CreateAdditionalModules()
        {
            foreach (var definition in additionalModules ?? Array.Empty<BootstrapModuleDefinition>())
            {
                if (definition == null) throw new InvalidOperationException("비어 있는 부트스트랩 모듈 설정이 있습니다.");
                yield return definition.CreateModule() ?? throw new InvalidOperationException($"모듈을 만들지 못했습니다: {definition.name}");
            }
        }

        /// <summary>앱의 공통 서비스가 등록된 뒤 프로젝트가 초기화합니다.</summary>
        protected virtual void OnInitialized(ModuleRegistry app) { }

        protected virtual void Start()
        {
            var world = Unity.Entities.World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated) throw new InvalidOperationException("기본 ECS 월드가 필요합니다.");
            var root = world.GetOrCreateSystemManaged<GameRootSystem>();
            if (root.Runtime != null)
                throw new InvalidOperationException("ECS 앱이 이미 초기화되었습니다. 부트스트랩 초기화 경로를 하나만 사용하세요.");

            var sceneSystem = world.GetExistingSystemManaged<SceneEntitySystem>();
            if (sceneSystem == null) throw new InvalidOperationException("기본 ECS 씬 시스템이 필요합니다.");
            var modules = new List<IFrameworkModule>
            {
                CreateSceneModule() ?? throw new InvalidOperationException("씬 모듈이 필요합니다."),
                CreateResourcesModule(),
                CreateInputModule(),
                CreateLanguageModule(),
                CreateUIModule(),
                CreateObjectRegistryModule()
            };
            modules.AddRange(CreateAdditionalModules());

            var app = root.Initialize(modules.ToArray());
            sceneSystem.Configure(app);
            root.ShuttingDown += sceneSystem.Shutdown;
            if (app.Services.TryGet<GameFlow>(out var flow))
            {
                var update = world.GetExistingSystemManaged<GameFlowUpdateSystem>();
                var late = world.GetExistingSystemManaged<GameFlowLateUpdateSystem>();
                if (update == null || late == null) throw new InvalidOperationException("게임 흐름 시스템이 필요합니다.");
                update.Configure(app, null, OnInitialized);
                late.Flow = flow;
            }
            else OnInitialized(app);
        }
    }
}
