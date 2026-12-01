# 오브젝트와 ECS 구성

`WorkflowKit.Object.ObjectBase`는 GameObject의 공통 정의와 런타임 ECS 연결을 제공합니다.
프로젝트는 이를 상속해 캐릭터, 몬스터, 맵 오브젝트 등을 정의할 수 있습니다.
하나의 공통 베이커가 파생 클래스에도 적용되며, 기능을 선택할 때 별도
MonoBehaviour를 기능마다 붙이지 않습니다.

## 정의 에셋

1. `Assets > Create > WorkflowKit > Object > Features`에서 사용할 이동, AI 결정,
   프레임 애니메이션 기능 에셋을 만듭니다. 같은 기능을 다른 설정으로 여러 개 만들 수 있습니다.
2. `Assets > Create > WorkflowKit > Object > Definition`에서 정의 에셋을 만들고
   ID와 사용할 기능 목록을 설정합니다.
3. 프리팹이나 SubScene 오브젝트의 `ObjectBase` 또는 파생 컴포넌트에 Definition을 지정합니다.
   이 방식에서는 Definition의 ID가 기준입니다.

베이커는 공통 `ObjectIdentityComponent`와 각 기능이 지정한 ECS 컴포넌트를 추가합니다.
정의 에셋을 선택하지 않은 기존 오브젝트는 이전 `definitionId` 필드를 사용하고 공통
식별 컴포넌트만 추가합니다. 기능이 없는 객체도 정의할 수 있습니다. ID는
`FixedString64Bytes`에 들어가는 UTF-8 길이여야 합니다.

## CSV 테이블 사용

개별 Definition 에셋 대신 테이블을 선택할 수도 있습니다. 예시 CSV는 다음과 같습니다.
기능이 여러 개면 CSV 셀을 따옴표로 감쌉니다.

```csv
DefinitionId,Features
monster_001,"move,ai,animation"
door_001,
```

1. `Tools > WorkflowKit > Object > Import Definition CSV`로 CSV를 `TableAsset`으로 임포트합니다.
2. `Assets > Create > WorkflowKit > Object > Definition Table`을 만들고 Source에
   임포트한 에셋을 지정합니다. Feature Catalog에서 `move`, `ai`, `animation` 등의 키를
   해당 기능 에셋과 연결합니다. 이름은 프로젝트가 정합니다.
3. `ObjectBase`의 Definition Table에 설정 에셋을 연결하고 Definition Id에 행의 ID를 입력합니다.
   Definition과 Definition Table은 동시에 지정하지 않습니다.

빈 기능 셀은 공통 오브젝트 데이터만 만듭니다. 중복 ID, 알 수 없는 기능 키, 누락된
에셋과 같은 ECS 컴포넌트의 중복 기능은 오류로 처리합니다. 테이블의 기능 열은 기능
**설정 에셋을 선택**하며 속도나 프레임 수 등의 값은 선택한 기능 에셋이 보유합니다.
테이블 에셋을 갱신하면 베이커가 추적하는 의존성이 바뀌어 다시 베이킹됩니다.

프로젝트 코드에서는 기존 `TableAsset.Configure(TableDocument)`와
`ObjectDefinitionTable.Configure`로 표와 기능 키를 연결할 수도 있습니다.

## 기능 실행과 생명주기

베이킹은 데이터 구성 단계입니다. `MovementModule` 및 `AnimationModule` 등은 여전히
프로젝트가 앱 또는 씬의 `ModuleRegistry`에 등록해야 실행됩니다. AI 기능은
`AiDecisionComponent`를 준비할 뿐 자동으로 판단을 요청하지 않습니다. `AiModule`에
프로젝트의 `IAiDecisionPolicy`를 연결하고 `EcsQueue<AiRequestBufferElement>`로 요청해야 합니다.
애니메이션 기능은 ECS 프레임 재생 데이터만 준비합니다. Unity `Animator` 제어는 별도의
`IAnimationBackend`가 필요합니다. 이동 데이터는 `LocalTransform`을 갱신하며 별도의
GameObject `Transform` 동기화는 자동으로 수행하지 않습니다.

런타임 GameObject는 `Initialize(world, entity)`로 기존 엔티티에 연결하거나,
`TryInitializeFromPrefab(scope, prefab)`으로 범위 소유 ECS 프리팹을 생성해 연결할 수
있습니다. 이때 프리팹은 미리 베이킹되어 해당 월드에서 사용 가능한 Entity여야 합니다.
`IsBound`는 현재 연결의 유효성을 검사하고 `TryGetComponentData`와 `TrySetComponentData`는
이미 구성된 컴포넌트만 읽고 씁니다. 이 API는 Unity 메인 스레드에서 사용합니다.
`OnBound`와 `OnReleased`를 파생 클래스에서 확장할 수 있으며 재연결 전에는 `Release`를
호출합니다. GameObject 파괴 시에도 연결이 해제됩니다. 파생 클래스가 `OnDestroy`를
재정의하면 `base.OnDestroy()`를 호출해야 합니다.

`Release`는 엔티티를 파괴하지 않습니다. `TryInitializeFromPrefab`으로 만든 엔티티는
전달한 `ModuleRegistry`의 `EntityScope`가 소유하고 범위 해제 시 정리합니다. 풀을
사용하는 프로젝트는 대여·반납과 연결·해제를 함께 처리해야 합니다. SubScene의
베이킹은 런타임 GameObject와 Entity를 자동 연결하지 않습니다.

프로젝트 전용 기능은 `ObjectFeatureDefinition<T>`를 상속해 `IComponentData` 초기값을
반환할 수 있습니다. 월드에 필요한 시스템은 프로젝트 모듈에서 별도로 등록합니다.
