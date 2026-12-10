# WPF MVP 구현 상태

- 기준일: 2026-12-10
- 현재 단계: 공명자 카탈로그 수동 등록 및 관리 기능 구현
- 검증 상태: GitHub 소스 반영 / Windows 빌드 및 실행 미검증

## 구현된 항목

- WPF 프로젝트를 기존 WinForms와 별도로 유지
- 로컬 데이터 경로: %LOCALAPPDATA%/TheEndOfWandering/wandering.db
- SQLite 연결 생성 및 WAL 설정
- PRAGMA user_version 기반 첫 마이그레이션
- SchemaMigrations 기록
- GameResonators 카탈로그 테이블 및 이름 인덱스
- 공명자 이름/속성/무기 종류 수동 등록
- 공명자 목록과 등록 수 대시보드 표시
- 앱 재시작 후 DB에서 목록 재조회
- 목록에서 수동 등록 공명자 선택 및 정보 수정
- 수동 등록 공명자 비활성화(소프트 비활성화)
- 비활성화 시 DB 행을 삭제하지 않고 IsAvailable=0으로 보존
- SQL 입력값은 매개변수로 전달
- 공식 카탈로그 항목은 수동 편집/비활성화 대상에서 제외

## 현재 DB 마이그레이션 범위

현재 실제 코드의 migration 1은 SchemaMigrations와 GameResonators만 생성한다. DATABASE_SCHEMA.md에 정의된 빌드/스탯/에코/스캔 테이블은 아직 코드에 적용되지 않았다. 해당 테이블은 후속 migration에서 추가할 예정이다. 설계 문서의 전체 스키마를 구현 완료로 간주하지 않는다.

## 수동 등록 데이터 의미

현재 공명자 등록은 게임 공식 카탈로그와 동기화된 데이터가 아니라 사용자가 직접 입력한 로컬 항목이다. GameKey는 manual: 접두사와 GUID를 사용해 충돌을 피한다. 이름/속성/무기 종류는 사용자가 입력한 문자열 그대로 보존한다.

수정 및 비활성화 기능은 GameKey가 manual:로 시작하는 항목에만 적용된다. 비활성화된 항목은 기본 목록 조회에서 제외되지만 데이터베이스에는 남는다.

## 다음 작업

1. Windows 환경에서 .NET 10 SDK로 솔루션 Restore/Build
2. SQLite migration 및 수동 CRUD 통합 테스트
3. 빌드 스냅샷/스탯/에코 테이블 추가 migration
4. 빌드 생성 및 조회 기능
5. Domain/Application/Infrastructure 계층 분리

## 미검증 항목

- 이 작업 환경에서 Windows WPF 앱을 실행하지 않았다.
- 컴파일/런타임 테스트 통과를 주장하지 않는다.
- OCR 및 게임 데이터 API는 아직 연결되지 않았다.
