# Windows 배포 패키지

## 지원 대상

- 64비트 Windows 데스크톱
- Windows x64용 self-contained WPF 게시 결과
- .NET 데스크톱 런타임을 별도로 설치하지 않아도 실행할 수 있도록 런타임을 패키지에 포함합니다.

## 사용자 실행 방법

1. GitHub Releases에서 The-End-of-Wandering-<버전>-win-x64.zip 파일을 받습니다.
2. ZIP 파일을 새 폴더에 압축 해제합니다.
3. 폴더 안의 TheEndOfWandering.Wpf.exe를 실행합니다.
4. OCR 기능을 사용할 때는 패키지에 포함된 tessdata 폴더를 그대로 유지합니다.

## 사용자 데이터

앱 데이터베이스와 사용자 이미지는 기본적으로 현재 Windows 사용자 프로필의 LocalApplicationData 아래에 저장됩니다. 앱 실행 파일을 새 버전으로 교체하거나 배포 폴더를 옮겨도 해당 사용자 데이터 폴더는 자동으로 삭제되지 않습니다.

새 버전으로 교체하기 전에 앱의 전체 DB 백업 기능을 이용해 백업하는 것을 권장합니다. 기존 데이터베이스는 앱의 스키마 마이그레이션을 통해 갱신됩니다.

## 릴리스 생성

저장소의 main 브랜치에 변경 사항을 병합한 뒤 v<버전> 형식의 Git 태그를 푸시하면 Windows Release Package 워크플로가 실행됩니다.

예시 명령:

    git tag v0.1.0
    git push origin v0.1.0

워크플로는 Windows x64 self-contained 게시물을 만들고 ZIP 아카이브를 생성합니다. 태그 푸시로 실행된 경우 동일한 아카이브를 GitHub Release에 첨부합니다. workflow_dispatch는 이 워크플로가 저장소 기본 브랜치에 포함된 경우 사용할 수 있습니다. 현재 기본 브랜치가 master인 동안에는 main에 병합된 변경을 기준으로 버전 태그를 푸시해 실행합니다.

## 현재 배포 제한

- 이 패키지는 설치 프로그램(MSI/MSIX)이 아니라 압축 해제형 ZIP 배포입니다.
- 코드 서명 인증서는 아직 구성되어 있지 않습니다.
- 릴리스 전에 실제 Windows 환경에서 첫 실행, DB 생성/마이그레이션, OCR 데이터 로딩, 백업/복원을 수동 검증해야 합니다.
- 이미지 및 게임 관련 데이터의 출처와 이용 조건은 별도로 확인해야 합니다.
