# 공통 UI와 부트스트랩

## 문자열

`WorkflowBootstrap`의 Languages에 `StringLanguageAsset`을 지정하면 `LanguageModule`이
앱 범위의 `LanguageManager`를 등록합니다. 기존 XLSX 임포터로 만든 언어 에셋을 사용할 수
있으며, 각 테이블에는 설정한 fallback 언어 에셋이 필요합니다.
리소스 키를 통해 로드할 경우 Bootstrap의 Initial Language Asset Keys에 대상 및 fallback
에셋 키를 모두 입력합니다. 등록된 `LanguageAssetLoader`는 기존 `ResourceManager`의 제공자를
사용하므로 프로젝트가 Addressables 제공자를 선택할 수 있습니다. 초기 언어 로드가 끝난 뒤
Bootstrap 초기화 콜백이 진행됩니다. 로드 실패는 `Initialization` 작업과 Unity 로그에서
확인할 수 있습니다. 이후 언어 전환도 `LanguageAssetLoader.LoadAsync`로 요청할 수 있습니다.
키를 지정하면 로드한 에셋 목록이 직접 지정한 Languages 목록을 교체합니다. 초기화가 끝나기 전에
Bootstrap GameObject가 파괴되면 초기 로드가 취소됩니다.

* `UIConstString`: TMP 컴포넌트에 고정 키를 지정합니다. 활성화 중 언어 변경 시 자동 갱신합니다.
  직접 쓰기를 끄면 `TryResolve` 또는 `ValueChanged`로 다른 표시 컴포넌트가 문구를 사용할 수 있습니다.
  전역 키 또는 표·TID·필드 조합을 선택할 수 있습니다.
* `UIStringKey`: 코드에서 `SetTextSmart(new StringKey("key"), TextArg.Raw(value))`를 호출해
  동적 인자를 표시합니다. 마지막 번역 조합은 언어 변경이나 뷰 재활성화 시 다시 해석됩니다.
  `SetTextSmart()`는 내용을 비웁니다. 원시 문구도 보관하여 표현 정책이 바뀌면 다시 처리합니다.

두 컴포넌트의 Inspector에서 언어 에셋의 키와 문구를 검색할 수 있습니다. 기본 월드 외의
언어 매니저를 사용하면 `Bind`로 명시적으로 연결하고, 풀에 반환할 때 필요한 프로젝트의
바인딩과 데이터 정리는 뷰 수명에 맞춰 처리합니다.

필요하면 `LanguageFontPresentation` 에셋에서 언어별 TMP 폰트와 스프라이트를 지정하고 각
문자열 컴포넌트의 표현 설정에 연결합니다. 에셋에 빠진 언어는 fallback 에셋을 사용합니다.
프로젝트 전용 입력 아이콘이나 이름 있는 토큰은 `LocalizedTextPresentation`을 상속하여
`PrepareFormat`에서 포맷 전 이스케이프하고 `ProcessText`에서 치환합니다. 키보드·패드 토큰과
플랫폼별 키 선택 규칙은 프로젝트가 제공합니다. 공용 문자열 참조는 최대 16단계까지 해석합니다.

## 버튼 상호작용

UGUI `Button`에 `UIInteractionFeedback`을 추가합니다. Animator와 `Normal`, `Hover`,
`Pressed`, `Selected`, `Disabled`, `Click` 트리거를 지정하면 포인터, 선택과 Button 클릭을
따라 연출합니다. 필요하지 않은 트리거는 빈 문자열로 둘 수 있습니다. 실제 클릭 이벤트는
기존 `Button.onClick`을 사용하며, 스크립트의 `StateChanged`로 다른 표시 구현을 연결할 수
있습니다. 동일 Animator를 사용한다면 Button 자체의 Animation Transition과 중복 재생되지
않도록 설정하세요. 씬에는 프로젝트 입력 방식에 맞는 `EventSystem`과 입력 모듈이 필요합니다.
`UIInteractionEffect`를 구현하면 같은 상태 변경을 프로젝트의 트윈, 머티리얼, 사운드 등에
연결할 수 있습니다. 첫 상태는 즉시 적용하도록 전달되며 비활성화 시 `ResetEffect`가 호출됩니다.

`WorkflowButton`은 UGUI Button의 대체 컴포넌트로, 독립적인 논리 선택 상태와 선택·비선택
비주얼, 드래그 임계값을 넘긴 포인터 클릭 방지, 선택적 포인터 클릭 지연을 제공합니다.
`UIInteractionFeedback`을 함께 사용하면 클릭 연출이 지연된 동작보다 먼저 실행됩니다.
키보드 포커스와 포인터 호버는 별도로 확인할 수 있고, 논리 선택이 있으면 선택 상태를
표시합니다. `UIInteractionGate`를 프로젝트에서 구현해 최상위 모달 외의 입력을 차단할 수
있으며, 프로젝트가 모달 범위와 레이캐스트 정책을 관리해야 합니다. 클릭 지연 중 버튼이
비활성화되면 대기 중인 클릭은 취소됩니다.
프로젝트는 `BindInteractionGate`로 정책을 연결하고 모달 상태가 바뀔 때
`RefreshInteraction`을 호출해 기본 UGUI 표시와 피드백을 즉시 갱신할 수 있습니다.

화면 전체의 열기·닫기 연출은 `BaseUIView`의 `BaseUIAnimation`과
`AnimatorUIAnimation`을 사용합니다. Animator Animation Event로 `CompleteOpen` 또는
`CompleteClose`를 호출하거나, 해당 Animator 상태에 `UIAnimationCompletionBehaviour`를
추가해 상태가 끝날 때 알릴 수 있습니다. 프로젝트의 연출 방식에 맞춰 한 경로를 선택하세요.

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
파생 Bootstrap에서 `Start` 또는 `OnDestroy`를 재정의한다면 각각 `base.Start()`와
`base.OnDestroy()`를 호출해야 초기화와 취소가 유지됩니다.
