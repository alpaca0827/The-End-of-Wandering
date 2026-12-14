# WPF MVP 구현 상태

- 기준일: 2026-12-10
- 작업 브랜치: `fix/wpf-startup-uri`
- PR: #1
- 현재 범위: WPF 시작 기반, 수동 빌드/스탯 관리, 에코 5슬롯 관리

## 구현된 항목

- 기존 WinForms 프로젝트를 유지하면서 별도 WPF 프로젝트 구성
- WPF와 독립적인 `TheEndOfWandering.Domain` 클래스 라이브러리 생성 (`net10.0`, WPF/SQLite 참조 없음)
- 공명자·빌드·스탯·에코 조회 모델을 Domain 프로젝트로 이동하고 WPF/통합 테스트에서 참조
- `TheEndOfWandering.Application` 프로젝트를 생성하고 Domain만 참조하도록 구성
- 공명자/빌드/에코 저장소 인터페이스를 Application 계층에 정의
- WPF ViewModel과 MainWindow가 구체 SQLite 저장소 대신 Application 인터페이스 및 유스케이스에 의존하도록 변경
- Application 계층에 BuildUseCases, ResonatorUseCases, EchoUseCases를 추가해 빌드·공명자·에코 작업 진입점을 캡슐화
- WPF ViewModel은 저장소 인터페이스를 직접 호출하지 않고 Application 유스케이스를 통해 조회·등록·수정·비활성화·저장·삭제 작업 수행
- Domain `BuildRules`/`EchoRules`에서 빌드 메타데이터·스탯 및 에코 슬롯·옵션의 핵심 불변 조건을 검증
- Application UseCases는 Domain 규칙을 호출하고 Repository 작업을 조율하며, SQLite Repository의 저장 직전 검증은 방어 계층으로 유지
- Application UseCases에서 공명자 이름 입력을 사전 검증
- 통합 테스트에 공백 이름, 잘못된 레벨/슬롯, 비정상 숫자 입력 거부 사례 추가
- Application 유스케이스 통합 테스트에 공명자 이름/분류 값 정리, 수동 공명자 수정·비활성화 및 비활성화 이후 수정/재비활성화 차단 검증 추가
- Application 유스케이스의 잘못된 공명자·빌드·에코 ID 및 슬롯 입력 거부 검증 추가
- `BuildRules`/`EchoRules` 직접 검증 테스트에 정상 입력, 경계값, 잘못된 ID·수집 방식·슬롯·코스트, 중복 키, null 및 NaN/Infinity 거부 사례 추가
- WPF 시작점에서 ResonatorUseCases, BuildUseCases, EchoUseCases를 조립하고 ViewModel에 주입
- `TheEndOfWandering.Infrastructure` 프로젝트를 추가하고 Domain/Application 참조 구성
- SQLite 연결·마이그레이션 및 Resonator/Build/Echo Repository를 Infrastructure로 이동
- WPF 프로젝트에서 SQLite 패키지 직접 참조를 제거하고 Infrastructure만 참조
- SQLite 통합 테스트를 WPF UI와 분리해 Infrastructure 프로젝트만 참조하도록 변경
- 솔루션과 Windows CI 경로 필터에 Application 프로젝트 추가
- 솔루션에 Domain 프로젝트 등록 및 WPF → Domain 단방향 프로젝트 참조 구성
- WPF 앱 진입점에서 SQLite 초기화 후 MainWindow 생성
- 로컬 SQLite 경로 및 WAL/외래 키 활성화
- 순차 스키마 마이그레이션
- 공명자 카탈로그 수동 등록/조회/수정/비활성화 기반
- 수동 Draft 빌드 생성 및 빌드 이력 조회
- 빌드별 공명자 스탯 저장과 상세 조회
- Draft 저장 시 스탯을 미검증 상태로 저장
- 사용자가 빌드를 확정하면 스탯 검증, Confirmed 상태 변경, CurrentBuilds 포인터 갱신을 단일 트랜잭션으로 처리
- 에코 슬롯 1~5 수동 등록/교체/제거
- 에코 비용, 세트, 레벨, 주옵션, 부옵션 저장 및 빌드별 재조회
- Confirmed 빌드의 에코/에코 스탯 스냅샷 변경을 SQLite 트리거로 차단
- Draft 에코 교체 시 부옵션 cascade 삭제가 정상 동작하도록 schema v4 반영
- 임시 SQLite DB를 사용하는 통합 테스트 프로젝트 및 GitHub Actions 구성
- Windows 데스크톱에서 WPF 메인 화면 시작을 수동 확인
- WPF 사이드바의 공명자·빌드 기록·에코 관리 항목을 해당 편집 영역으로 이동하도록 연결하고, 미구현 스캔 센터·파티 프리셋·설정 항목은 준비 중으로 비활성화
- WinForms SQLite DB를 읽기 전용으로 검증한 뒤 공명자와 현재 스탯을 WPF DB에 Imported/NeedsReview 빌드로 복사하는 이관 기능 추가
- 원본 경로와 공명자 ID 기준 이관 기록을 저장해 동일 파일 재가져오기 중복 방지
- 기존 DB 이관 테스트에 WPF DB 자체 선택, 누락 파일, 취소 토큰, 필수 열 누락 원본 거부 및 실패 시 이관 매핑 미생성 검증 추가
- WPF 빌드 기록 상세 영역에 상태별 검토 안내 추가: `NeedsReview` 가져오기 데이터는 스탯 검토 후 확정하도록 안내하고, Draft/Confirmed 상태도 구분 표시
- 이관 전 SQLite quick_check 및 필수 테이블/열 구조 확인, 전체 이관을 WPF DB 단일 트랜잭션으로 처리
- WPF 화면에 WinForms DB 선택/가져오기 UI 추가
- WinForms 이관 결과에 원본/유효/제외/신규/중복 공명자 수와 스탯 수를 구분해 표시하고, 재이관 시 중복 스탯 수를 별도 집계
- 통합 테스트에 이름이 비어 있는 원본 공명자 제외 집계와 원본·유효·이관·중복 스탯 수 일치 검증 추가
- NeedsReview 이관 빌드의 스탯을 가장 최근의 다른 Confirmed 빌드와 비교하는 검토 표 추가
- 스탯 비교에서 일치, 값 차이, 가져온 기록에만 존재, 확정 빌드에만 존재하는 항목을 구분
- Domain 스탯 비교 규칙의 정상·차이·누락 사례를 통합 테스트에서 검증

## 보안 및 의존성

- `Microsoft.Data.Sqlite`를 10.0.13으로 업데이트
- 이 버전은 수정된 `SQLitePCLRaw.bundle_e_sqlite3` 2.1.13 이상을 의존성으로 사용하므로 GHSA-2m69-gcr7-jv3q 대상 버전(2.1.11 이하)을 벗어난다.
- NuGet Restore 결과 NU1903 경고 없음

## 검증 결과

- GitHub Actions run 48526011982: 성공 (기존 SQLite/빌드 기능)
- GitHub Actions run 48529705810: 성공 (Infrastructure 분리 후 WPF Release 빌드 및 SQLite 통합 테스트)
- Application BuildUseCases의 생성·조회·확정, ResonatorUseCases의 등록·조회, EchoUseCases의 슬롯 저장·조회·제거를 SQLite 통합 테스트에서 검증
- WPF Release 빌드: 성공, 경고 0개, 오류 0개
- SQLite 통합 테스트: 성공
- 테스트 범위: DB 초기화, Draft 저장, 스탯 저장/검증 상태, 빌드 확정, 현재 빌드 포인터, 입력 검증, 외래 키, 에코 슬롯 저장/교체 및 확정 스냅샷 보호
- 사용자가 Windows 데스크톱에서 최신 브랜치의 WPF 메인 화면 실행을 확인했다. 화면 내 각 기능의 동작 검증은 별도로 진행해야 한다.

## 아직 남은 작업

1. Windows 데스크톱에서 WPF 앱 실행 및 화면/버튼 동작 수동 검증 (사이드바 섹션 이동 포함)
2. 기존 WinForms Release 빌드 및 SelfTest 결과 기록
3. 기존 DB 샘플 복사본의 무결성 및 데이터 이관 기준 검증 (자동 통합 테스트 추가, 실제 사용자 DB로 최종 확인 필요)
4. Domain 규칙 직접 테스트 및 Application 유스케이스의 공명자 수명주기·식별자 경계 테스트 추가 완료 (최신 CI 결과 확인 대기)
5. 공명자/에코 카탈로그 데이터 공급 방식 확정
6. OCR 캡처·파싱·검토 파이프라인 구현
7. 에코 보관함, 분석, 파티 프리셋, 백업/복원, 배포 기능 구현

## 데이터 보존 원칙

- 기존 WinForms 앱과 데이터는 WPF 전환 및 이관 검증이 끝날 때까지 보존한다.
- 가져오기 대상은 공명자 메타데이터와 현재 스탯이다. 과거 스캔 이력, 스크린샷, 초상화 파일, 설정은 이번 이관 범위에 포함하지 않는다.
- 이관된 빌드는 OCR/기존 수집 결과의 정확성을 보장하지 않으므로 NeedsReview 상태로 저장하고 자동 확정하지 않는다.
- 기존 DB를 자동으로 덮어쓰거나 마이그레이션하지 않는다.
- OCR 결과와 수동 입력은 검토/확정 흐름을 거치며, Confirmed 스냅샷은 수정하지 않는다.

- NeedsReview 및 Draft 빌드의 스탯을 표 형태로 직접 수정·저장하는 검토 UI 추가
- 스탯 수정은 트랜잭션으로 교체 저장하며, 확정 빌드 수정은 Application과 Repository 양쪽에서 차단
- 수정된 스탯은 수동 수정 출처로 저장하고 빌드 확정 전까지 미검증 상태 유지
- 통합 테스트에서 NeedsReview 스탯 수정 성공, Confirmed 스탯 수정 거부, 잘못된 빌드 ID 거부 검증


## 빌드 메타데이터 편집
- Draft 및 NeedsReview 빌드의 게임 버전, 레벨, 돌파, 공명 체인, 메모를 편집할 수 있습니다.
- Application/Domain 계층에서 ID와 숫자 범위를 검증하고 Repository는 트랜잭션 및 상태 조건으로 저장합니다.
- Confirmed 빌드는 메타데이터 수정이 차단됩니다.
- SQLite 통합 테스트에서 저장 후 재조회, 잘못된 레벨 거부, 확정 빌드 수정 거부를 확인합니다.


## 가져온 빌드 메타데이터 비교
- NeedsReview 빌드를 최근 Confirmed 빌드와 비교해 게임 버전, 레벨, 돌파, 공명 체인의 일치 여부를 표시합니다.
- 메모는 빌드별 사용자 기록이므로 비교 대상에서 제외합니다.
- Domain 비교 규칙에서 일치/차이 사례를 통합 테스트로 검증합니다.


## 빌드 이력 필터 및 정렬
- 빌드 기록 목록에 전체/Draft/NeedsReview/Confirmed 상태 필터를 추가했습니다.
- 기록은 캡처 시각 기준 최신순으로 표시합니다.
- 필터는 화면 표시만 변경하며 DB의 빌드 상태나 기록을 수정하지 않습니다.


## 빌드 간 비교
- 빌드 기록에서 현재 선택 빌드와 비교할 다른 빌드를 직접 선택할 수 있습니다.
- 두 빌드의 게임 버전/레벨/돌파/공명 체인, 스탯, 에코 5슬롯을 비교합니다.
- 에코 비교에는 이름, 코스트, 세트, 레벨, 주옵션 및 부옵션이 포함됩니다.
- 비교는 읽기 전용이며 원본 빌드 데이터에 영향을 주지 않습니다.
- 에코 슬롯 비교 규칙을 Domain 계층의 `BuildEchoComparisonRules`로 분리했습니다.
- 통합 테스트에서 동일 에코, 옵션/코스트 차이, 한쪽에만 존재하는 슬롯, 양쪽 빈 슬롯을 검증합니다.

## 공명자별 현재 빌드 표시
- 빌드 이력 조회 시 `CurrentBuilds`를 기준으로 현재 빌드 여부를 함께 가져옵니다.
- 현재 빌드에는 `현재 빌드`, 나머지 기록에는 `과거 기록` 라벨을 표시합니다.
- 최신 캡처 시각으로 현재 빌드를 추정하지 않고, 확정 시 갱신된 DB 포인터를 기준으로 합니다.
- 새 Draft 또는 NeedsReview 기록은 현재 빌드를 바꾸지 않습니다.
- 같은 공명자의 새 빌드를 확정하면 이전 현재 빌드는 과거 기록으로 남고, 다른 공명자의 현재 빌드에는 영향을 주지 않습니다.
- SQLite 통합 테스트에서 현재 표시, Draft의 비영향, 현재 빌드 교체, 공명자 간 독립성을 검증합니다.

## 과거 빌드에서 새 Draft 복사

- 빌드 이력에서 선택한 빌드의 메타데이터, 공명자 스탯, 에코 5슬롯 및 주옵션/부옵션을 새 Draft로 복사합니다.
- SQLite 단일 트랜잭션으로 새 빌드와 하위 데이터를 생성하므로 중간 실패 시 불완전한 복사본이 남지 않습니다.
- 복사 대상이 Confirmed여도 원본 스냅샷은 읽기만 하며 변경하지 않습니다.
- 새 Draft의 스탯과 에코는 모두 수동 출처 및 미검증 상태로 저장됩니다.
- 새 Draft 생성만으로 CurrentBuilds 포인터를 변경하지 않습니다.
- 거부된 빌드는 복사할 수 없으며, WPF 빌드 이력 상세에 복사 버튼을 추가했습니다.
- 통합 테스트에서 메타데이터/스탯/에코 복사, 미검증 상태, 현재 빌드 비영향, 원본 확정 기록 보존을 검증합니다.

## 독립 에코 보관함

- 빌드에 장착되지 않은 에코를 별도 SQLite 보관함에 저장합니다.
- 에코 이름, 코스트, 세트, 레벨, 주옵션, 부옵션을 보관합니다.
- 보관함 목록을 조회하고 선택한 항목의 정보를 편집기에 불러와 메타데이터와 옵션을 수정할 수 있습니다.
- 선택한 에코를 현재 선택된 Draft/NeedsReview 빌드의 슬롯에 적용할 수 있습니다.
- 보관함 항목 삭제는 보관함 레코드만 삭제하며 기존 빌드 스냅샷은 변경하지 않습니다.
- 스키마 v6에서 EchoLibrary와 EchoLibraryStats를 추가하고 기존 v5 데이터베이스도 순차 업그레이드합니다.
- 통합 테스트에서 v4 업그레이드, 보관함 저장/조회/수정/삭제, 빌드 슬롯 적용 및 이미 장착된 스냅샷의 독립성을 검증합니다.
