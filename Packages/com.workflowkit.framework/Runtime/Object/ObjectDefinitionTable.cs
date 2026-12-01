using System;
using System.Collections.Generic;
using UnityEngine;
using WorkflowKit.Data;

namespace WorkflowKit.Object
{
    /// <summary>테이블의 기능 키를 Unity 기능 설정 에셋에 연결합니다.</summary>
    [Serializable]
    public sealed class ObjectFeatureEntry
    {
        [SerializeField] private string key;
        [SerializeField] private ObjectFeatureDefinition feature;
        public string Key => key;
        public ObjectFeatureDefinition Feature => feature;

        public ObjectFeatureEntry() { }

        public ObjectFeatureEntry(string key, ObjectFeatureDefinition feature)
        {
            this.key = key;
            this.feature = feature;
        }
    }

    /// <summary>TableAsset의 DefinitionId와 Features 열에서 오브젝트 구성을 조회합니다.</summary>
    [CreateAssetMenu(menuName = "WorkflowKit/Object/Definition Table", fileName = "ObjectDefinitionTable")]
    public sealed class ObjectDefinitionTable : ScriptableObject
    {
        [SerializeField] private TableAsset source;
        [SerializeField] private ObjectFeatureEntry[] featureCatalog = Array.Empty<ObjectFeatureEntry>();
        public TableAsset Source => source;

        /// <summary>임포트한 표와 프로젝트가 사용할 기능 키를 연결합니다.</summary>
        public void Configure(TableAsset table, IReadOnlyList<ObjectFeatureEntry> entries)
        {
            if (table == null) throw new ArgumentNullException(nameof(table));
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var next = new ObjectFeatureEntry[entries.Count];
            for (int i = 0; i < next.Length; i++) next[i] = entries[i];
            source = table;
            featureCatalog = next;
        }

        /// <summary>지정 ID의 기능을 찾아 누락, 중복과 잘못된 키를 검증합니다.</summary>
        public IReadOnlyList<ObjectFeatureDefinition> Resolve(string definitionId)
        {
            if (source == null) throw new InvalidOperationException("오브젝트 정의 테이블이 필요합니다.");
            if (string.IsNullOrWhiteSpace(definitionId)) throw new ArgumentException("오브젝트 정의 ID가 필요합니다.", nameof(definitionId));
            var catalog = new Dictionary<string, ObjectFeatureDefinition>(StringComparer.Ordinal);
            foreach (var entry in featureCatalog ?? Array.Empty<ObjectFeatureEntry>())
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Key) || entry.Feature == null)
                    throw new InvalidOperationException("기능 목록의 키와 에셋을 확인하세요.");
                if (!catalog.TryAdd(entry.Key.Trim(), entry.Feature))
                    throw new InvalidOperationException($"오브젝트 기능 키가 중복되었습니다: {entry.Key}");
            }

            var table = source.Read();
            TableValidation.ValidateUniqueKey(table, "DefinitionId");
            table.Column("Features");
            var key = definitionId.Trim();
            for (int i = 0; i < table.RowCount; i++)
            {
                var row = table.Row(i);
                if (!string.Equals(row["DefinitionId"].Trim(), key, StringComparison.Ordinal)) continue;
                var selected = new List<ObjectFeatureDefinition>();
                string value = row["Features"].Trim();
                if (value.Length != 0)
                {
                    foreach (string item in value.Split(','))
                    {
                        string featureKey = item.Trim();
                        if (featureKey.Length == 0 || !catalog.TryGetValue(featureKey, out var feature))
                            throw new FormatException($"행 {row.SourceRow}: 알 수 없는 오브젝트 기능 '{featureKey}'.");
                        selected.Add(feature);
                    }
                }
                ObjectDefinition.ValidateFeatures(selected);
                return selected.AsReadOnly();
            }
            throw new KeyNotFoundException($"오브젝트 정의 ID를 찾을 수 없습니다: {key}");
        }
    }
}
