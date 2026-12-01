using UnityEngine;

namespace WorkflowKit.Core
{
    /// <summary>씬의 진입 컴포넌트가 인스턴스를 한 개씩 등록하는 기반입니다.</summary>
    /// <typeparam name="T">씬에서 생성할 싱글턴 타입입니다.</typeparam>
    public abstract class MonoSingleton<T> : MonoBehaviour where T : MonoSingleton<T>
    {
        public static T Instance { get; private set; }

        /// <summary>활성 인스턴스를 등록하고 중복 컴포넌트를 해제합니다.</summary>
        protected virtual void Awake()
        {
            if (Instance == null) Instance = (T)this;
            else if (Instance != this) Destroy(this);
        }

        /// <summary>현재 인스턴스의 정적 참조를 해제합니다.</summary>
        protected virtual void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
