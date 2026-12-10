# The End of Wandering

명조: 워더링 웨이브(Wuthering Waves)의 공명자 정보를 **읽기 전용**으로 수집·정리하는 Windows 데스크톱 도우미입니다.
게임 화면을 캡처해 OCR로 능력치를 읽고, 로컬 SQLite 데이터베이스에 저장합니다.
게임 파일이나 메모리를 수정하지 않으며, 네트워크를 사용하지 않습니다.

## 주요 기능

- **공명자 도감** — 스캔한 공명자를 카드로 확인하고, 카드를 열어 능력치를 직접 수정
- **스캔** — 수동 스캔 및 사용자가 공명자를 전환하는 동안 화면이 안정되면 자동으로 인식하는 보조 수집
- **피해 계산기** — 공격력 · 피해 증가 · 치명타 기대값 · 에코 교체 증가율 · 부옵션 효율 계산
- **스캔 기록** — 성공/실패 이력과 실패 사유 확인
- **데이터 관리** — 백업, 전체 삭제, 데이터베이스 무결성 검사
- **설정** — OCR 언어, 자동 저장 기준, 캡처 주기, 초상화 영역, 스크린샷 보관 등

UI는 모두 한국어이며, 어두운 테마와 청록색 강조 색을 사용합니다.

## 요구 사항

- Windows 10/11 (x64)
- [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) — 실행 시
- .NET 8 SDK — 빌드 시

OCR은 NuGet으로 포함된 Tesseract 5를 사용하며, `kor` · `eng` 학습 데이터가 `Assets/tessdata`에 함께 들어 있습니다.

## 빌드

```powershell
dotnet build src\WuwaScanner\WuwaScanner.csproj -c Release
```

또는 저장소 루트에서:

```powershell
dotnet build "The End of Wandering.sln" -c Release
```

## 실행

```powershell
dotnet run --project src\WuwaScanner\WuwaScanner.csproj
```

빌드 후 실행 파일:

```text
src\WuwaScanner\bin\Debug\net8.0-windows\WuwaScanner.exe
src\WuwaScanner\bin\Release\net8.0-windows\WuwaScanner.exe
```

## 사용 방법

1. 게임을 창 모드 또는 테두리 없는 창 모드로 실행합니다.
2. 앱의 **스캔** 화면에서 `스캔 화면 열기`로 게임 창을 앞으로 가져옵니다.
3. 공명자 상세 화면(능력치가 보이는 화면)에서 `수동 스캔`을 누릅니다.
4. 결과를 확인하고 필요하면 값을 수정한 뒤 저장합니다.
5. 자동 보조 수집을 사용하는 경우, `자동 수집 시작` 후 게임에서 공명자를 직접 전환하면 화면이 안정될 때마다 인식합니다.

> 자동 수집은 **화면 변화 감지**만 사용합니다. 키 입력·마우스 조작·게임 자동화는 하지 않습니다.

## 데이터 저장 위치

모든 데이터는 이 PC의 로컬 폴더에만 저장됩니다.

```text
%LocalAppData%\TheEndOfWandering\
├─ wuwa-scanner.db     SQLite 데이터베이스
├─ portraits\          공명자 초상화
├─ screenshots\        스캔 스크린샷(설정에서 켠 경우)
├─ logs\               실행 로그
└─ exports\            내보내기 파일
```

데이터베이스 경로를 직접 백업하거나 **데이터 관리 → 백업**을 사용할 수 있습니다.
경로는 가능한 한 데이터 폴더 기준 상대 경로로 저장되어 백업이 다른 위치에서도 유지됩니다.

## 안전 범위

이 앱은 다음을 **하지 않습니다**.

- 게임 파일, 메모리, 패킷 수정
- DLL 인젝션, API 후킹, 안티치트 우회
- 네트워크 트래픽 가로채기
- 허가되지 않은 게임 플레이 자동화

화면 캡처는 Windows의 창 캡처 API를 사용하는 **읽기 전용** 방식입니다.
게임 이용 약관과 커뮤니티 정책을 확인한 뒤 사용하세요. 이 도구는 Kuro Games와 무관합니다.

## 정확도와 보정

- OCR은 게임의 실제 글꼴·해상도·UI 배치에 따라 정확도가 달라집니다.
- 읽지 못한 값은 **비워 두며**, 추측해서 채우지 않습니다.
- 부분 스캔은 기존에 저장된 값을 지우지 않고 새로 읽은 값만 갱신합니다.
- 실패한 스캔은 기존 데이터를 덮어쓰지 않습니다.
- 초상화 영역과 OCR 인식률은 **설정** 화면의 초상화 좌표 및 스캔 옵션으로 조정할 수 있습니다.

실제 게임 화면에서 처음 사용할 때는 수동 스캔으로 결과를 확인하고, 필요하면 저장 전에 값을 수정하는 것을 권장합니다.

## 자체 검증

프레임워크 없이 동작하는 콘솔 기반 검증 프로그램이 포함되어 있습니다.

```powershell
# 계산식 · 파서 · DB · 설정 · 이미지 저장
dotnet run --project tests\WuwaScanner.SelfTest

# 위 항목 + 합성 이미지 OCR
dotnet run --project tests\WuwaScanner.SelfTest -- --with-ocr

# 위 항목 + UI 스냅샷 PNG 생성
dotnet run --project tests\WuwaScanner.SelfTest -- --snapshots C:\temp\wuwa-snapshots
```

## 프로젝트 구조

```text
src/WuwaScanner/
├─ App/            WinForms UI (페이지, 컨트롤, 테마)
├─ Assets/         공명자 도감 JSON, Tesseract tessdata
├─ Capture/        게임 프로세스/창 감지, 화면 캡처, 프레임 모니터
├─ Core/           경로, 로깅, 모델, 설정, 스캐너 서비스, 피해 계산
├─ Data/           SQLite 스키마와 저장소
└─ Ocr/            Tesseract 래퍼, 전처리, 파서, 분석기

tests/WuwaScanner.SelfTest/   콘솔 기반 자체 검증 및 UI 스냅샷
```

## 라이선스

개인용 동반 도구입니다. Wuthering Waves 및 관련 자산의 권리는 Kuro Games에 있습니다.
