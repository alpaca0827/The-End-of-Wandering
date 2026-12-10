# WPF MVP 구현 상태

- 기준일: 2026-12-10
- 현재 단계: 공명자 카탈로그 및 수동 Draft 빌드/공명자 스탯 입력 구현
- 검증 상태: GitHub 소스 반영 / Windows 빌드 및 실행 미검증

## 구현된 항목

- WPF 프로젝트를 기존 WinForms와 별도로 유지
- 로컬 데이터 경로: %LOCALAPPDATA%/TheEndOfWandering/wandering.db
- SQLite 연결 생성, WAL 설정 및 모든 연결에서 외래 키 활성화
- PRAGMA user_version 및 SchemaMigrations 기반 순차 마이그레이션
- migration 1: GameResonators 카탈로그 및 이름 인덱스
- migration 2: GameEchoes, ResonatorBuilds, CurrentBuilds, ResonatorStats, Echoes, EchoStats, ScanSessions, ScanFieldResults
- BuildRepository에서 수동 Draft 빌드 생성, 공명자별 빌드 이력 조회, 빌드 스탯 조회 지원\n- 빌드 헤더와 공명자 스탯을 단일 SQLite 트랜잭션으로 저장\n- 스탯 키 중복, 빈 키, 유효하지 않은 숫자 값 검증\n- WPF 화면에서 공명자 선택 후 게임 버전/레벨/돌파/공명 체인/메모 및 스탯 입력\n- 수동 입력 스탯은 Source=Manual 및 IsVerified=1로 저장\n- 선택 공명자의 Draft/NeedsReview/Confirmed 등 빌드 이력 표시
- 빌드 생성 시 수집 방식과 레벨/돌파/공명 체인 입력값 검증
- 빌드 생성은 INSERT ... RETURNING으로 생성 ID를 확인하고 트랜잭션으로 처리
- 현재 빌드가 동일 공명자의 Confirmed 빌드만 참조하도록 트리거 적용
- Confirmed 빌드의 일반 수정 및 삭제 방지 트리거 적용
- 공명자 이름/속성/무기 종류 수동 등록
- 공명자 목록과 등록 수 대시보드 표시
- 앱 재시작 후 DB에서 목록 재조회
- 목록에서 수동 등록 공명자 선택 및 정보 수정
- 수동 등록 공명자 비활성화(소프트 비활성화)
- 비활성화 시 DB 행을 삭제하지 않고 IsAvailable=0으로 보존
- SQL 입력값은 매개변수로 전달
- 공식 카탈로그 항목은 수동 편집/비활성화 대상에서 제외

## 실제 구현 범위와 주의사항

migration 2는 빌드/스탯/에코/스캔 데이터를 저장할 테이블과 일부 무결성 제약을 생성한다. 현재 구현된 빌드 편집은 수동 Draft 생성과 공명자 기본 스탯 입력 및 이력 표시 범위다. 에코 슬롯/옵션 편집, 빌드 확정 및 현재 빌드 지정, 빌드 상세 스탯 재조회 UI는 아직 구현되지 않았다.

수동 등록 공명자는 게임 공식 카탈로그와 동기화된 데이터가 아니라 사용자가 직접 입력한 로컬 항목이다. GameKey는 manual: 접두사와 GUID를 사용해 충돌을 피한다. 이름/속성/무기 종류는 사용자가 입력한 문자열 그대로 보존한다.

수정 및 비활성화 기능은 GameKey가 manual:로 시작하는 항목에만 적용된다. 비활성화된 항목은 기본 목록 조회에서 제외되지만 데이터베이스에는 남는다.

기존 WinForms DB는 자동으로 가져오지 않는다. 기존 스캔 이력만으로 과거 전체 빌드나 에코 구성을 재구성하지 않는다.

## 다음 작업

1. Windows 환경에서 .NET 10 SDK로 솔루션 Restore/Build 및 migration 실행 검증
2. 격리된 임시 DB를 사용하는 migration/CRUD 통합 테스트
3. 빌드 생성 화면 및 스탯 저장 Repository 구현
4. 에코 5슬롯 및 메인/서브 스탯 저장 기능 구현
5. 빌드 조회/확정 및 현재 빌드 연결 화면 구현
6. Domain/Application/Infrastructure 계층 분리

## 미검증 항목

- 이 작업 환경에서 Windows WPF 앱을 실행하지 않았다.
- 컴파일/런타임 테스트 통과를 주장하지 않는다.
- OCR 및 게임 데이터 API는 아직 연결되지 않았다.


## 최근 추가 구현 — 빌드 검토 및 확정

- 빌드 이력에서 항목을 선택하면 해당 빌드의 저장 스탯을 조회한다.
- Draft/NeedsReview 빌드만 확정할 수 있도록 UI 상태를 제한한다.
- 확정은 하나의 SQLite 트랜잭션에서 스탯 검증 처리, 빌드 상태 Confirmed 전환, CurrentBuilds 포인터 갱신을 수행한다.
- 수동 입력 스탯은 Draft 저장 시 IsVerified=0이며, 사용자가 확정할 때 IsVerified=1 및 VerifiedAt을 기록한다.
- 통합 테스트 프로젝트를 추가했으며 Windows GitHub Actions에서 실행하도록 구성했다. 현재 커밋의 워크플로 결과는 확인 대기 중이다.


## 최근 추가 구현 — 에코 5슬롯 수동 관리

- Draft/NeedsReview 빌드의 1~5번 슬롯에 에코, 코스트, 세트 키, 레벨, 주옵션, 부옵션을 저장한다.
- 같은 슬롯을 다시 저장하면 기존 에코와 옵션을 한 트랜잭션으로 교체한다.
- 선택한 빌드의 에코 슬롯을 재조회하고, 슬롯 제거를 지원한다.
- 확정된 빌드의 Echoes/EchoStats INSERT·UPDATE·DELETE를 SQLite trigger로 차단한다.
- 빌드 확정 시 에코 및 에코 옵션도 검증 처리한다.
- 통합 테스트에 슬롯 저장·교체·범위 검증·확정 후 수정 차단을 추가했다. Windows Actions 실행 결과는 대기/검증 중이다.


## 마이그레이션 4 보완

- 에코 슬롯 교체 시 기존 Echoes 삭제가 EchoStats의 cascade delete를 발생시킨다.
- 기존 삭제 트리거가 cascade 중 부모 Echoes 행을 찾지 못해 Draft 에코 교체를 막는 문제를 확인했다.
- 스키마 버전 4에서 EchoStats 삭제 트리거를 수정해 Confirmed 빌드의 직접 삭제는 막고, 부모 에코 삭제에 따른 정상 cascade는 허용한다.
- 해당 회귀 테스트를 Windows 통합 테스트에 추가했다. 테스트 통과 여부는 최신 Actions 결과로 확인한다.
