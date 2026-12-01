using UnityEngine;

namespace WorkflowKit.Data.Editor
{
    /// <summary>자료형과 컬럼명은 워크북에서 읽고 Unity의 출력 위치만 지정합니다.</summary>
    [CreateAssetMenu(menuName = "WorkflowKit/Data/XLSX Import Profile", fileName = "XlsxDataImportProfile")]
    public sealed class XlsxDataImportProfile : BaseXlsxImportProfile
    {
        [Tooltip("생성된 행과 ScriptableObject 클래스가 저장될 Assets 폴더입니다.")]
        public string generatedFolder = "Assets/00.Script/Game/Data/Generated";

        [Tooltip("워크북당 생성할 행과 에셋 클래스를 둘 네임스페이스입니다.")]
        public string namespaceName = "Game.Data";

        [Tooltip("eType처럼 단순 이름으로 지정한 열거형을 선언한 프로젝트 클래스입니다.")]
        public string enumContainer;

        [Tooltip("노란색으로 채운 TID 셀이 있는 행만 읽습니다.")]
        public bool requireYellowTid = true;

        [Tooltip("데이터 표의 string 열까지 직렬화합니다. 참고용 문자열은 해제한 상태에서 사용합니다.")]
        public bool includeStringColumns;
    }
}
