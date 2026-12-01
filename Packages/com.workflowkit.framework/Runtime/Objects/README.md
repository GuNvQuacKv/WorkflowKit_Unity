# Object 기반 구조

`WorkflowKit.Objects.ObjectBase`는 GameObject에 붙이는 공통 기반입니다. 프로젝트는
`ObjectBase`, `CharacterBase`, `MapObjectBase`를 상속해 프리팹별 동작을 구현할 수 있습니다.
예를 들어 캐릭터 기반을 한 번 더 상속하여 몬스터와 보스를 확장할 수 있습니다.

```csharp
using WorkflowKit.Objects;

public class Monster : CharacterBase { }
public class Boss : Monster { }
public class Door : MapObjectBase { }
```

`Base`에는 GameObject 기반 클래스, `Baking`에는 ECS 변환과 공통 데이터,
`Spawning`에는 ECS 엔티티 생성·회수 요청과 모듈이 있습니다. `ObjectModule`은
베이킹된 ECS 프리팹을 인스턴스화하며 GameObject를 직접 생성하거나 자동으로
`ObjectBase.Initialize`를 호출하지는 않습니다. GameObject와 엔티티 연결이 필요한
프로젝트는 유효한 ECS 월드와 엔티티로 `Initialize`를 호출하고 사용을 마칠 때
`Release`를 호출합니다.

`ObjectKind`는 기존 오브젝트, 캐릭터, 맵 오브젝트의 큰 분류를 유지합니다.
몬스터·보스처럼 프로젝트별로 세분화할 데이터나 동작은 파생 클래스와 별도의
ECS 컴포넌트로 정의합니다. 파생 GameObject 클래스에도 공통 베이커가 적용됩니다.

## 0.0.1에서 변경된 이름

기존 코드를 사용하는 프로젝트는 `WorkflowKit.World`를 `WorkflowKit.Objects`로,
`WorldObject`를 `ObjectBase`로 변경합니다. `Character`와 `MapObject`는 각각
`CharacterBase`와 `MapObjectBase`, `WorldObjectKind`와 `WorldObjectComponent`는
각각 `ObjectKind`와 `ObjectComponent`, `WorldModule`은 `ObjectModule`로 변경되었습니다.
생성·회수 요청 타입의 이름은 유지되지만 네임스페이스는 변경되었습니다.
Unity에서 기존 씬과 프리팹의 스크립트 연결 및 베이킹 결과를 확인하세요.
