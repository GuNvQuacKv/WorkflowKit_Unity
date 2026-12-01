using System;
using UnityEngine;
using WorkflowKit.Data.Editor;

namespace WorkflowKit.Strings.Editor
{
    /// <summary>번역 원본과 언어별 에셋의 공통 경로를 지정합니다.</summary>
    [CreateAssetMenu(menuName = "WorkflowKit/Strings/XLSX Import Profile", fileName = "XlsxStringImportProfile")]
    public sealed class XlsxStringImportProfile : BaseXlsxImportProfile
    {
        [Tooltip("번역이 비었을 때 사용하는 언어입니다. 이 언어의 열이 모든 필드에 필요합니다.")]
        public string fallbackLanguage = "KO";

        [Tooltip("키를 C#으로 생성할 Assets 아래의 폴더입니다.")]
        public string generatedFolder = "Assets/00.Script/Game/Strings/Generated";

        [Tooltip("생성된 키 클래스의 네임스페이스입니다.")]
        public string namespaceName = "Game.Strings";

        [Tooltip("워크북명_필드_TID와 다른 프로젝트용 키를 허용합니다.")]
        public bool allowCustomKeys;

        [Tooltip("파싱에서 제외할 이 프로젝트의 메모 열입니다.")]
        public string[] extraMetadataColumns = Array.Empty<string>();
    }
}
