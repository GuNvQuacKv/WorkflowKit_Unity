# 공통 UI와 부트스트랩

## 문자열

`WorkflowBootstrap`의 Languages에 `StringLanguageAsset`을 지정하면 `LanguageModule`이
앱 범위의 `LanguageManager`를 등록합니다. 기존 XLSX 임포터로 만든 언어 에셋을 사용할 수
있으며, 각 테이블에는 설정한 fallback 언어 에셋이 필요합니다.

* `UIConstString`: TMP 컴포넌트에 고정 키를 지정합니다. 활성화 중 언어 변경 시 자동 갱신합니다.
* `UIStringKey`: 코드에서 `SetTextSmart(new StringKey("key"), TextArg.Raw(value))`를 호출해
  동적 인자를 표시합니다. 마지막 번역 조합은 언어 변경이나 뷰 재활성화 시 다시 해석됩니다.
  `SetTextSmart(string)`으로 직접 지정한 문구는 언어 변경 시 바꾸지 않습니다.

두 컴포넌트의 Inspector에서 언어 에셋의 키와 문구를 검색할 수 있습니다. 기본 월드 외의
언어 매니저를 사용하면 `Bind`로 명시적으로 연결하고, 풀에 반환할 때 필요한 프로젝트의
바인딩과 데이터 정리는 뷰 수명에 맞춰 처리합니다.

## 버튼 상호작용

UGUI `Button`에 `UIInteractionFeedback`을 추가합니다. Animator와 `Normal`, `Hover`,
`Pressed`, `Selected`, `Disabled`, `Click` 트리거를 지정하면 포인터, 선택과 Button 클릭을
따라 연출합니다. 필요하지 않은 트리거는 빈 문자열로 둘 수 있습니다. 실제 클릭 이벤트는
기존 `Button.onClick`을 사용하며, 스크립트의 `StateChanged`로 다른 표시 구현을 연결할 수
있습니다. 동일 Animator를 사용한다면 Button 자체의 Animation Transition과 중복 재생되지
않도록 설정하세요. 씬에는 프로젝트 입력 방식에 맞는 `EventSystem`과 입력 모듈이 필요합니다.

화면 전체의 열기·닫기 연출은 `BaseUIView`의 `BaseUIAnimation`과
`AnimatorUIAnimation`을 사용합니다. 이 컴포넌트의 완료는 Animator Animation Event로
`CompleteOpen` 또는 `CompleteClose`를 호출해야 합니다.

## 부트스트랩 씬

1. `Tools > WorkflowKit > Bootstrap > Create Bootstrap Scene`으로 `WorkflowBootstrap`이
   포함된 씬을 만들거나, 기존 씬을 Project 창에서 선택한 뒤 `Use Selected Scene`을 실행합니다.
   기존 씬을 사용할 때는 직접 `WorkflowBootstrap` 컴포넌트를 배치해야 합니다.
2. 부트스트랩 컴포넌트에 필요한 언어 에셋과 프로젝트 모듈 설정을 지정합니다.
3. `Tools > WorkflowKit > Start Bootstrap Scene`으로 실행합니다. `Use Bootstrap Scene On Play`가
   켜져 있으면 다른 씬을 편집 중이어도 일반 Play가 선택한 씬에서 시작됩니다.
4. 플레이어 빌드에서도 부트스트랩이 먼저 실행되도록 Build Settings의 첫 활성 씬으로 추가합니다.
   부트스트랩 씬을 선택한 프로젝트는 빌드 전에 이 순서를 검사합니다.

`WorkflowBootstrap`은 기본 ECS World에 Scene, Resources, Input, Language, UI와
ObjectRegistry 모듈을 한 번 등록합니다. 프로젝트는 `BootstrapModuleDefinition` 에셋이나
`WorkflowBootstrap` 파생 클래스로 추가 모듈, 기본 모듈의 제공자와 초기화 동작을 바꿀 수 있습니다.
기본 Input 모듈은 입력 관리자를 만들지만 입력 소스를 자동으로 선택하지 않습니다.
다음 씬으로의 전환 및 프로젝트 화면 등록도 프로젝트가 결정합니다.

기존 프로젝트가 `BaseSceneSystem` 또는 `BaseGameEntitySystem`으로 같은 World를 이미
초기화한다면 `WorkflowBootstrap`과 동시에 사용하지 말고 초기화 경로를 하나로 통일해야
합니다. 부트스트랩 설정은 해당 프로젝트의 `ProjectSettings/WorkflowKitBootstrap.asset`에
보관됩니다. 에디터 시작 씬 설정은 빌드 설정을 자동으로 변경하지 않습니다.
