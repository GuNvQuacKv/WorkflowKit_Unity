using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Entities.Serialization;
using WorkflowKit.Core;

namespace WorkflowKit.Scene
{
    /// <summary>프로젝트가 씬 경로에 등록하는 ECS 데이터, 모듈과 수명 규칙입니다.</summary>
    public abstract class BaseSceneEntity : IBaseEntity
    {
        public SceneDefinition Definition { get; }

        /// <summary>런타임 정책을 씬 에셋 또는 Unity 씬 이름에 연결합니다.</summary>
        /// <param name="scenePath">대응하는 Unity 씬 이름 또는 에셋 경로입니다.</param>
        /// <param name="lifetime">씬을 교체하거나 Override로 열 때 적용할 기본 수명입니다.</param>
        protected BaseSceneEntity(string scenePath, SceneLifetime lifetime = SceneLifetime.Transition)
        {
            if (string.IsNullOrWhiteSpace(scenePath)) throw new ArgumentException("씬 엔티티에 경로가 필요합니다.", nameof(scenePath));
            Definition = new SceneDefinition(ProjectPath.Normalize(scenePath.Trim()), lifetime);
        }

        /// <summary>씬 인스턴스의 컴포넌트와 필수 SubScene 버퍼를 생성합니다.</summary>
        /// <param name="scope">씬 데이터 엔티티의 소유 범위입니다.</param>
        /// <returns>씬 데이터를 가진 ECS 엔티티입니다.</returns>
        public virtual Entity Create(EntityScope scope) => scope.Create(typeof(SceneEntityComponent), typeof(SceneSubSceneBufferElement));

        /// <summary>이 씬이 독립적으로 소유하고 로드할 베이킹된 SubScene을 반환합니다.</summary>
        /// <returns>필수 SubScene의 에셋 참조입니다.</returns>
        public virtual IReadOnlyList<EntitySceneReference> GetRequiredSubScenes() => Array.Empty<EntitySceneReference>();

        /// <summary>씬 ECS 데이터가 준비되면 등록할 모듈을 만듭니다.</summary>
        /// <returns>씬 인스턴스와 함께 소유할 모듈 목록입니다.</returns>
        public virtual IFrameworkModule[] CreateSceneModules() => Array.Empty<IFrameworkModule>();

        /// <summary>필수 SubScene을 모두 로드한 뒤 추가 진입 조건을 확인합니다.</summary>
        /// <param name="world">씬 엔티티와 SubScene 데이터가 있는 월드입니다.</param>
        /// <param name="scene">씬 런타임 데이터 엔티티입니다.</param>
        /// <returns>모듈을 시작할 수 있으면 참입니다.</returns>
        public virtual bool IsSceneDataReady(Unity.Entities.World world, Entity scene) => true;

        /// <summary>씬이 처음 준비되어 ECS 범위를 시작할 때 실행합니다.</summary>
        /// <param name="scope">씬의 서비스와 엔티티 소유 범위입니다.</param>
        /// <param name="scene">씬 런타임 데이터 엔티티입니다.</param>
        public virtual void OnSceneReady(ModuleRegistry scope, Entity scene) { }

        /// <summary>Override 아래에서 씬 범위를 보존하고 실행을 중지할 때 실행합니다.</summary>
        /// <param name="scope">보존 중인 씬 범위입니다.</param>
        /// <param name="scene">일시 중지된 씬 런타임 데이터 엔티티입니다.</param>
        public virtual void OnSceneSuspended(ModuleRegistry scope, Entity scene) { }

        /// <summary>보존한 씬이 다시 활성화될 때 실행합니다.</summary>
        /// <param name="scope">다시 실행하는 기존 씬 범위입니다.</param>
        /// <param name="scene">복귀하는 씬 런타임 데이터 엔티티입니다.</param>
        public virtual void OnSceneResumed(ModuleRegistry scope, Entity scene) { }

        /// <summary>씬 범위 또는 월드를 종료할 때 소유 서비스를 해제하기 전에 실행합니다.</summary>
        /// <param name="scope">종료할 씬 범위입니다.</param>
        /// <param name="scene">정리할 씬 런타임 데이터 엔티티입니다.</param>
        public virtual void OnSceneExiting(ModuleRegistry scope, Entity scene) { }
    }
}
