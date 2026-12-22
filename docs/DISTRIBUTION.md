# Windows 배포 패키지

## 지원 대상

- 64비트 Windows 데스크톱
- Windows x64용 self-contained WPF 게시 결과
- .NET 데스크톱 런타임을 별도로 설치하지 않아도 실행할 수 있도록 런타임을 패키지에 포함합니다.

## 사용자 실행 방법

1. GitHub Releases에서 The-End-of-Wandering-<버전>-win-x64.zip 파일과 같은 이름의 `.zip.sha256` 체크섬 파일을 받습니다.
2. ZIP 파일의 SHA-256 값을 체크섬 파일과 비교해 다운로드 무결성을 확인합니다.
3. ZIP 파일을 새 폴더에 압축 해제합니다.
4. 폴더 안의 TheEndOfWandering.Wpf.exe를 실행합니다.
5. OCR 기능을 사용할 때는 패키지에 포함된 tessdata 폴더를 그대로 유지합니다.

PowerShell에서 다운로드한 ZIP의 체크섬을 확인하는 예시:

```powershell
$archive = Get-ChildItem .\The-End-of-Wandering-*-win-x64.zip | Select-Object -First 1
$expected = (Get-Content "$($archive.FullName).sha256").Split(' ')[0]
$actual = (Get-FileHash $archive.FullName -Algorithm SHA256).Hash

if ($actual -ne $expected) {
    throw "ZIP 체크섬이 일치하지 않습니다. 파일을 다시 다운로드하세요."
}

Write-Host "SHA-256 확인 완료"
```

## MSI 설치 패키지

ZIP 배포와 별도로 WiX 기반의 사용자 단위(per-user) MSI를 만들 수 있습니다.

```powershell
dotnet tool restore
./scripts/New-WindowsInstaller.ps1
```

- `dotnet publish`(win-x64, self-contained) 결과를 `artifacts/publish`에 만들고, `artifacts/installer/TheEndOfWandering-<버전>.msi`를 생성합니다.
- 버전을 지정하지 않으면 `src/TheEndOfWandering.Wpf/TheEndOfWandering.Wpf.csproj`의 `Version` 값을 사용합니다.
- 설치 위치는 `%LocalAppData%\Programs\The End of Wandering`이며 관리자 권한이 필요 없습니다. 시작 메뉴 바로가기를 만듭니다.
- 사용자 데이터(`%LocalAppData%\TheEndOfWandering`)는 설치 폴더와 분리되어 있으므로 제거해도 삭제되지 않습니다.
- MSI 버전은 숫자 `major.minor.build`만 지원하므로 `v1.2.3-rc.1` 같은 사전 릴리스 태그로는 만들 수 없습니다.
- 이미 게시된 `artifacts/publish`를 재사용하려면 `-SkipPublish`를 지정합니다.

WPF 빌드 워크플로가 매 빌드마다 MSI 생성까지 검증합니다. 숫자 버전 태그(`v1.2.3`)로 릴리스 워크플로를 실행하면 MSI가 Actions 아티팩트와 GitHub Release 자산에 함께 첨부되며, 코드 서명은 아직 구성되어 있지 않습니다.

## 사용자 데이터

앱 데이터베이스와 사용자 이미지는 기본적으로 현재 Windows 사용자 프로필의 LocalApplicationData 아래에 저장됩니다. 앱 실행 파일을 새 버전으로 교체하거나 배포 폴더를 옮겨도 해당 사용자 데이터 폴더는 자동으로 삭제되지 않습니다.

새 버전으로 교체하기 전에 앱의 전체 DB 백업 기능을 이용해 백업하는 것을 권장합니다. 기존 데이터베이스는 앱의 스키마 마이그레이션을 통해 갱신됩니다.

## 릴리스 생성

저장소의 main 브랜치에 변경 사항을 병합한 뒤 `v<major>.<minor>.<patch>` 형식의 Git 태그를 푸시하면 Windows Release Package 워크플로가 실행됩니다.

예시 명령:

```powershell
git tag v0.1.0
git push origin v0.1.0
```

워크플로는 Windows x64 self-contained 게시물을 만들고 ZIP 아카이브 및 SHA-256 체크섬 파일을 생성합니다. 체크섬은 생성 직후 다시 계산해 검증합니다. 두 파일 모두 Actions 아티팩트에 포함되며, 태그 푸시로 실행된 경우 GitHub Release에도 함께 첨부됩니다. 잘못된 형식의 버전 태그는 패키지 생성 단계에서 거부됩니다.

릴리스 패키징·설치 스크립트는 PowerShell 7(`pwsh`)에서 실행해야 합니다. Windows PowerShell 5.1은 ZIP 항목 구분자를 역슬래시로 기록해 비표준 아카이브를 만들기 때문에 명확한 오류와 함께 중단됩니다.

`workflow_dispatch`는 이 워크플로가 저장소 기본 브랜치에 포함된 경우 사용할 수 있습니다. 현재 기본 브랜치가 master인 동안에는 main에 병합된 변경을 기준으로 버전 태그를 푸시해 실행합니다.

## 현재 배포 제한

- ZIP 압축 해제형 배포가 기본이며, MSI는 빌드·검증만 되고 아직 Release에 첨부되지 않습니다.
- 코드 서명 인증서는 아직 구성되어 있지 않습니다.
- SHA-256은 다운로드 파일의 무결성을 확인하지만 게시자의 신원을 인증하지는 않습니다.
- 릴리스 전에 실제 Windows 환경에서 첫 실행, DB 생성/마이그레이션, OCR 데이터 로딩, 백업/복원을 수동 검증해야 합니다.
- 이미지 및 게임 관련 데이터의 출처와 이용 조건은 별도로 확인해야 합니다.
