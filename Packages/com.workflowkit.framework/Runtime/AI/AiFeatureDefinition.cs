using Unity.Entities;
using UnityEngine;
using WorkflowKit.Object;

namespace WorkflowKit.AI
{
    /// <summary>AI 결정 결과를 저장할 초기 데이터를 구성합니다.</summary>
    [CreateAssetMenu(menuName = "WorkflowKit/Object/Features/AI Decision", fileName = "AiFeature")]
    public sealed class AiFeatureDefinition : ObjectFeatureDefinition<AiDecisionComponent>
    {
        protected override AiDecisionComponent CreateInitialData() => new AiDecisionComponent { Target = Entity.Null };
    }
}
