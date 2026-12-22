# 지원 및 문제 신고

배포본은 [GitHub Releases](https://github.com/alpaca0827/The-End-of-Wandering/releases)에서 받을 수 있습니다. 문제가 있으면 이 문서를 먼저 확인하고, 해결되지 않으면 [이슈](https://github.com/alpaca0827/The-End-of-Wandering/issues)로 알려주세요.

## 먼저 확인할 것

- **Windows 10/11 x64**에서 실행해야 합니다. ZIP 배포본은 압축을 푼 폴더 전체를 유지해야 OCR이 동작합니다(`tessdata` 폴더 삭제 금지).
- **SmartScreen 경고**: 배포본은 아직 코드 서명이 없어 "Windows의 PC 보호" 경고가 나올 수 있습니다. Release의 체크섬 파일로 ZIP 무결성을 확인한 뒤 실행하세요.
- **MSI 설치**: 관리자 권한 없이 현재 사용자에 설치됩니다(`%LocalAppData%\Programs\The End of Wandering`).
- **OCR 인식이 부정확할 때**: 게임을 창 모드 또는 테두리 없는 창 모드로 두고, 스캔 결과를 저장 전에 직접 수정하세요. 확률·최적화 계산은 사용자가 입력한 가정 기반이라 실제 게임 공식과 다를 수 있습니다.
- **데이터가 사라진 것 같을 때**: 앱 데이터는 `%LocalAppData%\TheEndOfWandering`에 있습니다. 설정 화면의 전체 DB 백업/복원을 사용하고, 복원은 반드시 앱을 다시 실행하기 전에 확인하세요.

## 데이터·로그 위치

| 항목 | 경로 |
| --- | --- |
| WPF 데이터베이스 | `%LocalAppData%\TheEndOfWandering\wandering.db` |
| 기존 WinForms 데이터베이스 | `%LocalAppData%\TheEndOfWandering\wuwa-scanner.db` |
| 진단 로그 | `%LocalAppData%\TheEndOfWandering\Logs\app.log` |
| 에코/공명자 이미지 | `%LocalAppData%\TheEndOfWandering\EchoImages`, `ResonatorImages` |

마이그레이션 전에는 자동 백업이 같은 폴더에 생성됩니다(`wandering-pre-migration-v*-*.db`).

## 문제 신고 시 포함할 정보

1. 사용한 버전(Release 태그, 예: `v0.1.0`)과 설치 방식(ZIP/MSI)
2. Windows 버전과 화면 배율(예: Windows 11, 125%)
3. 재현 절차, 기대한 동작, 실제 동작
4. 가능하면 **설정 화면 → 진단 로그 내보내기**로 만든 ZIP 또는 `app.log`의 관련 부분

로그에는 예외 정보와 로컬 파일 경로가 포함될 수 있습니다. GitHub에 올리기 전에 계정 정보나 개인 경로가 없는지 확인하세요.

## 데이터 안전

- 문제를 신고하기 전에 **전체 DB 백업**을 만들어 두세요.
- DB 복원은 현재 데이터를 교체하므로 앱이 자동으로 만드는 안전 백업과 복원 후 재실행 안내를 따르세요.
- 원본 WinForms 앱과 데이터는 마이그레이션이 끝날 때까지 삭제하지 마세요.

## 알려진 제한

- 코드 서명 없음(SmartScreen 경고 가능)
- 실제 게임 화면 OCR 정확도는 해상도·글꼴·UI 배치에 따라 달라짐
- 공식 API 미연동(확인 전까지 OCR/수동 입력만 사용)
- 확률·최적화 계산은 사용자 입력 가정 기반의 추정치이며 실제 전투 결과를 보장하지 않음
