# 서드파티 고지

The End of Wandering은 다음 서드파티 소프트웨어와 데이터를 사용합니다. 배포물(ZIP·MSI)에 포함되는 항목과 빌드에만 쓰이는 항목을 구분해 기록합니다.

## 배포물에 포함되는 NuGet 패키지

| 패키지 | 라이선스 | 출처 |
| --- | --- | --- |
| Microsoft.Data.Sqlite, Microsoft.Data.Sqlite.Core | MIT | https://docs.microsoft.com/dotnet/standard/data/sqlite/ |
| SQLitePCLRaw.bundle_e_sqlite3, SQLitePCLRaw.core, SQLitePCLRaw.lib.e_sqlite3, SQLitePCLRaw.provider.e_sqlite3 | Apache-2.0 | https://github.com/ericsink/SQLitePCL.raw |
| Tesseract | Apache-2.0 | https://github.com/charlesw/tesseract |
| .NET 9 런타임·WPF (self-contained 게시에 포함) | MIT | https://github.com/dotnet/runtime, https://github.com/dotnet/wpf |

## OCR 학습 데이터

- `src/WuwaScanner/Assets/tessdata/kor.traineddata`, `eng.traineddata`: tesseract-ocr/tessdata (Apache-2.0) — https://github.com/tesseract-ocr/tessdata

## 게임 콘텐츠

- Wuthering Waves 관련 명칭·스탯 라벨·게임 데이터의 권리는 Kuro Games에 있습니다. 이 도구는 비공식 팬 도구이며 Kuro Games와 제휴하거나 공식 승인을 받지 않았습니다.

## 빌드 도구 (배포물에 포함되지 않음)

- WiX Toolset 5.0.2 (MS-RL) — https://wixtoolset.org/ : MSI 생성에만 사용
- .NET SDK, PowerShell 7 : 빌드·패키징 스크립트 실행

## 프로젝트 자체 라이선스

- 이 저장소는 아직 자체 라이선스를 명시하지 않았습니다(README: 개인용 동반 도구). 공개 배포 전에 결정이 필요합니다.

## 앱 아이콘

- `src/TheEndOfWandering.Wpf/Assets/app.ico`: 저장소에 출처가 기록되어 있지 않습니다. 배포 전 권리 확인이 필요합니다.
