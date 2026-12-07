# 변경 이력

## 0.0.2

- GameObject `ObjectBase`, ECS 오브젝트 정의·기능 베이킹, 테이블 연결과 오브젝트 등록 및 상태 저장 기반을 추가했습니다.
- 언어 에셋 비동기 로딩, TMP 문자열의 언어 변경 갱신, 언어별 글꼴과 프로젝트별 토큰 처리 확장점을 추가했습니다.
- UGUI 버튼의 선택·호버·드래그 방지와 선택적인 애니메이션 피드백을 추가했습니다.
- 부트스트랩 씬 생성·선택과 에디터 시작 메뉴, 공통 모듈 초기화 기반을 추가했습니다.

### 0.0.1에서 업데이트할 때

- `WorkflowKit.World`의 `WorldObject`는 `WorkflowKit.Object.ObjectBase`로 변경됐습니다. 이전 `Character`, `MapObject`, `WorldModule` 및 관련 타입을 사용하는 프로젝트는 자체 오브젝트와 ECS 기능 구성으로 옮겨야 합니다.
- 새 부트스트랩은 같은 ECS World를 초기화하는 기존 `BaseSceneSystem` 기반과 동시에 사용하지 않습니다. 프로젝트는 사용할 초기화 경로를 하나로 정해야 합니다.
- 프로젝트별 폰트, 입력 토큰, 버튼 연출, 언어 에셋과 시작 씬은 직접 설정합니다. 자세한 내용은 `Runtime/UI/README.md`와 `Runtime/Object/README.md`를 참고하세요.

## 0.0.1

- WorkflowKit UPM 패키지의 초기 버전입니다.
