using System;
using UnityEngine;
using WorkflowKit.Core;

namespace WorkflowKit.Save
{
    public interface ISaveStore
    {
        /// <summary>이름이 같은 저장 슬롯을 작성하거나 교체합니다.</summary>
        /// <param name="slot">저장 위치를 가리키는 슬롯 식별자입니다.</param>
        /// <param name="json">저장할 JSON입니다.</param>
        void Write(string slot, string json);

        /// <summary>이름이 같은 저장 슬롯을 읽습니다.</summary>
        /// <param name="slot">읽을 슬롯 식별자입니다.</param>
        /// <param name="json">읽은 JSON입니다.</param>
        /// <returns>슬롯이 있으면 참입니다.</returns>
        bool TryRead(string slot, out string json);
    }

    public sealed class SaveService
    {
        [Serializable]
        private sealed class Envelope
        {
            public int version;
            public string payload;
        }

        private readonly ISaveStore store;

        /// <summary>프로젝트가 지정한 저장소를 사용합니다.</summary>
        /// <param name="store">슬롯을 관리할 저장소입니다.</param>
        public SaveService(ISaveStore store)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>형식 버전과 데이터 JSON을 하나로 저장합니다.</summary>
        /// <typeparam name="T">Unity가 직렬화할 수 있는 데이터 타입입니다.</typeparam>
        /// <param name="slot">저장 슬롯입니다.</param>
        /// <param name="version">저장 데이터의 버전입니다.</param>
        /// <param name="data">저장할 데이터입니다.</param>
        public void Save<T>(string slot, int version, T data)
        {
            if (string.IsNullOrWhiteSpace(slot)) throw new ArgumentException("슬롯을 지정합니다.", nameof(slot));
            if (version < 1) throw new ArgumentOutOfRangeException(nameof(version));
            if (data == null) throw new ArgumentNullException(nameof(data));
            store.Write(slot, JsonUtility.ToJson(new Envelope { version = version, payload = JsonUtility.ToJson(data) }));
        }

        /// <summary>저장 슬롯의 형식 버전과 값을 읽습니다.</summary>
        /// <typeparam name="T">데이터를 읽을 직렬화 타입입니다.</typeparam>
        /// <param name="slot">복원할 슬롯입니다.</param>
        /// <param name="version">파일에 저장했던 버전입니다.</param>
        /// <param name="data">복원한 데이터입니다.</param>
        /// <returns>저장 데이터를 읽었으면 참입니다.</returns>
        public bool TryLoad<T>(string slot, out int version, out T data)
        {
            version = 0;
            data = default;
            if (string.IsNullOrWhiteSpace(slot) || !store.TryRead(slot, out var json) || string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                var envelope = JsonUtility.FromJson<Envelope>(json);
                if (envelope == null || envelope.version < 1 || string.IsNullOrWhiteSpace(envelope.payload)) return false;
                data = JsonUtility.FromJson<T>(envelope.payload);
                version = envelope.version;
                return true;
            }
            catch (ArgumentException) { return false; }
        }
    }

    public sealed class SaveModule : IFrameworkModule
    {
        private readonly ISaveStore store;

        /// <summary>저장 모듈에 프로젝트의 슬롯 저장소를 연결합니다.</summary>
        /// <param name="store">실제 저장과 읽기를 구현한 저장소입니다.</param>
        public SaveModule(ISaveStore store)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>현재 프레임워크에 버전 관리 저장 서비스를 등록합니다.</summary>
        /// <param name="context">저장 서비스를 등록할 월드 문맥입니다.</param>
        public void Register(ModuleContext context) => context.Services.Register(new SaveService(store));
    }
}
