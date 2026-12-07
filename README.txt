WorkflowKit 개발 작업공간

Unity Editor 6000.3.21f1에서 프로젝트 폴더를 엽니다.
Package Manager에 표시되는 WorkflowKit의 패키지 ID는 com.workflowkit.framework, 버전은 0.0.2입니다.

패키지 원본은 Packages/com.workflowkit.framework에서 수정합니다.
Runtime에는 공용 ECS 모듈, Editor에는 XLSX 데이터와 문자열 도구가 있습니다.
프로젝트에서 작성하는 씬, 리소스, 스크립트는 Assets 아래에 둡니다.
Docs의 PPT는 캡슐 ECS 실습을 설명한 참고 자료입니다.

이 GitHub 저장소에는 SHA-256을 지원하는 Git이 필요합니다.
Unity 6000.3.21f1에서 Git으로 설치하거나 갱신할 때는 아래 PowerShell에서 Editor를 엽니다.
예시의 Unity 실행 파일과 설치할 프로젝트 경로는 각 PC에 맞춥니다.

$env:GIT_DEFAULT_HASH = 'sha256'
& 'C:\Program Files\Unity 6000.3.21f1\Editor\Unity.exe' -projectPath 'D:\UnityProject'

열린 Editor의 Package Manager에서 + → Install package from git URL을 누르고 아래 주소를 입력합니다.

https://github.com/GuNvQuacKv/WorkflowKit_Unity.git?path=/Packages/com.workflowkit.framework#main

패치는 패키지 원본을 수정하고 main에 커밋과 푸시해서 전달합니다.
소비 프로젝트는 같은 Git URL을 다시 추가해 새로운 커밋을 받습니다.
0.0.2 릴리스를 고정하려면 주소의 #main을 #v0.0.2로 변경합니다.
재현 가능한 설치에는 릴리스 태그 또는 전체 커밋 SHA를 사용하고 packages-lock.json을 함께 커밋합니다.

SHA-1 Git 패키지도 쓰는 프로젝트에서는 이 저장소를 로컬에 clone해 연결할 수 있습니다.
Package Manager의 Install package from disk에서 clone한 Packages/com.workflowkit.framework/package.json을 선택합니다.
이 경우 clone에서 git pull을 실행해 새 커밋을 받습니다.
