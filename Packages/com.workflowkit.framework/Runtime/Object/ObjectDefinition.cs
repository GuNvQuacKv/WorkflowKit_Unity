using System;
using System.Collections.Generic;
using UnityEngine;

namespace WorkflowKit.Object
{
    /// <summary>오브젝트 ID와 베이킹할 기능을 정의하는 공유 데이터입니다.</summary>
    [CreateAssetMenu(menuName = "WorkflowKit/Object/Definition", fileName = "ObjectDefinition")]
    public sealed class ObjectDefinition : ScriptableObject
    {
        [SerializeField] private string definitionId;
        [SerializeField] private ObjectFeatureDefinition[] features = Array.Empty<ObjectFeatureDefinition>();

        public string DefinitionId => definitionId ?? string.Empty;
        public IReadOnlyList<ObjectFeatureDefinition> Features => Array.AsReadOnly(features ?? Array.Empty<ObjectFeatureDefinition>());

        /// <summary>프로젝트의 테이블 임포터 등에서 정의 데이터를 교체합니다.</summary>
        public void Configure(string id, IReadOnlyList<ObjectFeatureDefinition> selectedFeatures)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("오브젝트 정의 ID가 필요합니다.", nameof(id));
            if (selectedFeatures == null) throw new ArgumentNullException(nameof(selectedFeatures));
            var next = new ObjectFeatureDefinition[selectedFeatures.Count];
            for (int i = 0; i < next.Length; i++) next[i] = selectedFeatures[i];
            ValidateFeatures(next);
            definitionId = id;
            features = next;
        }

        /// <summary>빈 ID, 누락된 기능 또는 동일 ECS 컴포넌트를 추가하는 중복 기능을 거부합니다.</summary>
        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(DefinitionId)) throw new InvalidOperationException("오브젝트 정의 ID가 필요합니다.");
            ValidateFeatures(features ?? Array.Empty<ObjectFeatureDefinition>());
        }

        internal static void ValidateFeatures(IReadOnlyList<ObjectFeatureDefinition> selected)
        {
            var components = new HashSet<Type>();
            for (int i = 0; i < selected.Count; i++)
            {
                var feature = selected[i];
                if (feature == null) throw new InvalidOperationException($"오브젝트 기능 {i}번이 비어 있습니다.");
                Type type = feature.ComponentType;
                if (type == null || !type.IsValueType || !typeof(Unity.Entities.IComponentData).IsAssignableFrom(type))
                    throw new InvalidOperationException("오브젝트 기능에는 유효한 ECS 데이터 컴포넌트가 필요합니다.");
                if (type == typeof(ObjectIdentityComponent) || !components.Add(type))
                    throw new InvalidOperationException($"같은 ECS 컴포넌트가 중복되었습니다: {type.Name}");
            }
        }
    }
}
