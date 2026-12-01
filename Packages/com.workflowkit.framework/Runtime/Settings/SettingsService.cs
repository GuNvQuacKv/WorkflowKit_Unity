using System;
using UnityEngine;
using WorkflowKit.Core;

namespace WorkflowKit.Settings
{
    public interface ISettingsStore
    {
        /// <summary>지정한 설정 키를 조회합니다.</summary>
        /// <param name="key">설정 키입니다.</param>
        /// <param name="fallback">키가 없을 때 사용할 값입니다.</param>
        /// <returns>설정값 또는 기본값입니다.</returns>
        string Read(string key, string fallback);

        /// <summary>지정한 설정 키에 값을 저장합니다.</summary>
        /// <param name="key">설정 키입니다.</param>
        /// <param name="value">저장할 값입니다.</param>
        void Write(string key, string value);

        /// <summary>대기 중인 변경을 저장 매체에 반영합니다.</summary>
        void Flush();
    }

    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        /// <summary>Unity PlayerPrefs에서 문자열 설정을 읽습니다.</summary>
        /// <param name="key">조회할 키입니다.</param>
        /// <param name="fallback">초기 기본값입니다.</param>
        /// <returns>현재 저장된 설정값입니다.</returns>
        public string Read(string key, string fallback) => PlayerPrefs.GetString(key, fallback);

        /// <summary>Unity PlayerPrefs의 문자열 설정을 갱신합니다.</summary>
        /// <param name="key">저장할 키입니다.</param>
        /// <param name="value">적용할 값입니다.</param>
        public void Write(string key, string value) => PlayerPrefs.SetString(key, value);

        /// <summary>PlayerPrefs에 쌓인 값을 저장합니다.</summary>
        public void Flush() => PlayerPrefs.Save();
    }

    public sealed class SettingsService
    {
        private readonly ISettingsStore store;
        private readonly string prefix;

        /// <summary>프로젝트 키 접두어를 적용하는 설정 서비스를 만듭니다.</summary>
        /// <param name="store">설정값 저장 구현입니다.</param>
        /// <param name="prefix">이 프로젝트의 설정 키 접두어입니다.</param>
        public SettingsService(ISettingsStore store, string prefix)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            if (string.IsNullOrWhiteSpace(prefix)) throw new ArgumentException("설정 접두어를 지정합니다.", nameof(prefix));
            this.prefix = prefix + ".";
        }

        /// <summary>설정값을 가져옵니다.</summary>
        /// <param name="key">조회할 이름입니다.</param>
        /// <param name="fallback">설정이 없을 때 적용할 값입니다.</param>
        /// <returns>현재 설정값 또는 기본값입니다.</returns>
        public string Get(string key, string fallback = "") => store.Read(prefix + key, fallback);

        /// <summary>설정값을 갱신합니다.</summary>
        /// <param name="key">저장할 이름입니다.</param>
        /// <param name="value">저장할 문자열입니다.</param>
        public void Set(string key, string value) => store.Write(prefix + key, value);

        /// <summary>저장소에 누적된 설정 변경을 반영합니다.</summary>
        public void Flush() => store.Flush();
    }

    public sealed class SettingsModule : IFrameworkModule
    {
        private readonly string prefix;
        private readonly ISettingsStore store;

        /// <summary>프로젝트의 설정 이름과 저장소를 지정합니다.</summary>
        /// <param name="prefix">프로젝트 설정 접두어입니다.</param>
        /// <param name="store">프로젝트에서 사용할 설정 저장소입니다.</param>
        public SettingsModule(string prefix, ISettingsStore store = null)
        {
            this.prefix = prefix;
            this.store = store ?? new PlayerPrefsSettingsStore();
        }

        /// <summary>설정 저장 서비스를 등록합니다.</summary>
        /// <param name="context">서비스를 등록할 문맥입니다.</param>
        public void Register(ModuleContext context) => context.Services.Register(new SettingsService(store, prefix));
    }
}
