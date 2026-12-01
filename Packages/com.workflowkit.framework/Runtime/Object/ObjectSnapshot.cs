using System;
using System.Collections.Generic;
using UnityEngine;

namespace WorkflowKit.Object
{
    [Serializable]
    public sealed class ObjectComponentSnapshot
    {
        public string key;
        public int version;
        public string payload;
    }

    [Serializable]
    public sealed class ObjectSnapshotEntry
    {
        public string instanceId;
        public string definitionId;
        public List<ObjectComponentSnapshot> components = new();
    }

    /// <summary>Entity나 Unity 오브젝트 참조를 직접 저장하지 않는 직렬화 데이터입니다.</summary>
    [Serializable]
    public sealed class ObjectSnapshot
    {
        public List<ObjectSnapshotEntry> objects = new();
    }

    /// <summary>게임별 ECS 데이터를 안정적인 키와 버전으로 저장하는 규칙입니다.</summary>
    public interface IObjectStateCodec
    {
        string Key { get; }
        int Version { get; }
        bool TryCapture(ObjectBase instance, out string payload);
        Action PrepareRestore(ObjectBase instance, int version, string payload);
    }

    /// <summary>Unity JSON으로 직렬화 가능한 데이터 클래스를 사용하는 공통 코덱 기반입니다.</summary>
    public abstract class ObjectStateCodec<TData> : IObjectStateCodec where TData : class
    {
        public abstract string Key { get; }
        public virtual int Version => 1;
        protected abstract bool TryCaptureData(ObjectBase instance, out TData data);
        protected abstract void ApplyData(ObjectBase instance, TData data);
        protected virtual void ValidateData(ObjectBase instance, TData data) { }

        public bool TryCapture(ObjectBase instance, out string payload)
        {
            payload = null;
            if (!TryCaptureData(instance, out var data)) return false;
            if (data == null) throw new InvalidOperationException($"오브젝트 상태가 비어 있습니다: {Key}");
            ValidateData(instance, data);
            payload = JsonUtility.ToJson(data);
            return true;
        }

        public Action PrepareRestore(ObjectBase instance, int version, string payload)
        {
            if (version != Version) throw new InvalidOperationException($"지원하지 않는 오브젝트 상태 버전입니다: {Key} v{version}");
            if (string.IsNullOrWhiteSpace(payload)) throw new ArgumentException($"오브젝트 상태가 비어 있습니다: {Key}", nameof(payload));
            var data = JsonUtility.FromJson<TData>(payload);
            if (data == null) throw new FormatException($"오브젝트 상태를 읽을 수 없습니다: {Key}");
            ValidateData(instance, data);
            return () => ApplyData(instance, data);
        }
    }

    /// <summary>등록된 객체의 상태를 캡처하고 이미 생성된 객체에 복원합니다.</summary>
    public sealed class ObjectSnapshotSerializer
    {
        private readonly ObjectRegistry registry;
        private readonly List<IObjectStateCodec> codecs = new();
        private readonly Dictionary<string, IObjectStateCodec> byKey = new(StringComparer.Ordinal);

        public ObjectSnapshotSerializer(ObjectRegistry registry, IEnumerable<IObjectStateCodec> selectedCodecs)
        {
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
            if (selectedCodecs == null) throw new ArgumentNullException(nameof(selectedCodecs));
            foreach (var codec in selectedCodecs)
            {
                if (codec == null || string.IsNullOrWhiteSpace(codec.Key) || codec.Version < 1)
                    throw new ArgumentException("상태 코덱의 키와 버전을 확인하세요.", nameof(selectedCodecs));
                if (!byKey.TryAdd(codec.Key, codec)) throw new ArgumentException($"상태 코덱 키가 중복되었습니다: {codec.Key}");
                codecs.Add(codec);
            }
        }

        public ObjectSnapshot Capture()
        {
            var snapshot = new ObjectSnapshot();
            foreach (var entry in registry.GetRegistered())
            {
                var instance = entry.Value;
                var definitionId = GetDefinitionId(instance, entry.Key);
                var saved = new ObjectSnapshotEntry { instanceId = entry.Key, definitionId = definitionId };
                foreach (var codec in codecs)
                    if (codec.TryCapture(instance, out var payload))
                    {
                        if (string.IsNullOrWhiteSpace(payload)) throw new InvalidOperationException($"상태 페이로드가 비어 있습니다: {codec.Key}");
                        saved.components.Add(new ObjectComponentSnapshot { key = codec.Key, version = codec.Version, payload = payload });
                    }
                snapshot.objects.Add(saved);
            }
            return snapshot;
        }

        /// <summary>모든 ID와 데이터를 확인한 뒤 복원합니다. 오브젝트 생성은 프로젝트가 담당합니다.</summary>
        public void Restore(ObjectSnapshot snapshot)
        {
            if (snapshot == null || snapshot.objects == null) throw new ArgumentException("오브젝트 스냅샷이 필요합니다.", nameof(snapshot));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var operations = new List<Action>();
            foreach (var saved in snapshot.objects)
            {
                if (saved == null || string.IsNullOrWhiteSpace(saved.instanceId) || !ids.Add(saved.instanceId))
                    throw new FormatException("오브젝트 스냅샷에 빈 ID 또는 중복 ID가 있습니다.");
                if (!registry.TryGet(saved.instanceId, out var instance))
                    throw new InvalidOperationException($"복원할 오브젝트가 등록되지 않았습니다: {saved.instanceId}");
                if (string.IsNullOrWhiteSpace(saved.definitionId) || !string.Equals(saved.definitionId, GetDefinitionId(instance, saved.instanceId), StringComparison.Ordinal))
                    throw new InvalidOperationException($"오브젝트 정의가 일치하지 않습니다: {saved.instanceId}");
                if (saved.components == null) throw new FormatException($"오브젝트 상태 목록이 없습니다: {saved.instanceId}");
                var keys = new HashSet<string>(StringComparer.Ordinal);
                foreach (var component in saved.components)
                {
                    if (component == null || string.IsNullOrWhiteSpace(component.key) || !keys.Add(component.key))
                        throw new FormatException($"빈 상태 키 또는 중복 키가 있습니다: {saved.instanceId}");
                    if (!byKey.TryGetValue(component.key, out var codec))
                        throw new InvalidOperationException($"등록되지 않은 오브젝트 상태입니다: {component.key}");
                    var operation = codec.PrepareRestore(instance, component.version, component.payload);
                    if (operation == null) throw new InvalidOperationException($"상태 복원 작업이 없습니다: {component.key}");
                    operations.Add(operation);
                }
            }
            foreach (var operation in operations) operation();
        }

        private static string GetDefinitionId(ObjectBase instance, string instanceId)
        {
            var definitionId = instance.DefinitionId;
            if (string.IsNullOrWhiteSpace(definitionId))
                throw new InvalidOperationException($"오브젝트 정의 ID가 필요합니다: {instanceId}");
            if (instance.TryGetComponentData<ObjectIdentityComponent>(out var identity) &&
                !string.Equals(identity.DefinitionId.ToString(), definitionId, StringComparison.Ordinal))
                throw new InvalidOperationException($"연결된 엔티티의 정의가 일치하지 않습니다: {instanceId}");
            return definitionId;
        }
    }
}
