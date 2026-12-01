using Unity.Collections;
using Unity.Entities;
using System;
using System.Collections.Generic;

namespace WorkflowKit.Object
{
    /// <summary>오브젝트 공통 식별자와 정의에 선택된 기능을 베이킹합니다.</summary>
    [BakeDerivedTypes]
    public sealed class ObjectBaseBaker : Baker<ObjectBase>
    {
        public override void Bake(ObjectBase authoring)
        {
            var definition = authoring.Definition;
            var table = authoring.DefinitionTable;
            if (definition != null && table != null)
                throw new InvalidOperationException("오브젝트 정의 에셋과 정의 테이블 중 하나만 선택하세요.");

            IReadOnlyList<ObjectFeatureDefinition> features = null;
            if (definition != null)
            {
                DependsOn(definition);
                definition.Validate();
                features = definition.Features;
            }
            else if (table != null)
            {
                DependsOn(table);
                if (table.Source != null) DependsOn(table.Source);
                features = table.Resolve(authoring.DefinitionId);
            }

            var transformUsage = authoring.TransformUsage;
            if (features != null)
                foreach (var feature in features)
                {
                    DependsOn(feature);
                    transformUsage |= feature.RequiredTransformUsage;
                }
            var entity = GetEntity(transformUsage);
            AddComponent(entity, new ObjectIdentityComponent
            {
                DefinitionId = new FixedString64Bytes(authoring.DefinitionId)
            });

            if (features == null) return;
            foreach (var feature in features)
            {
                feature.Bake(this, entity);
            }
        }
    }
}
