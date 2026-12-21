# The End of Wandering — 데이터베이스 설계서

- 문서 버전: 0.1
- 작성일: 2026-12-10
- 상태: 초기 스키마 설계
- 기준 문서: `docs/PROJECT_DESIGN.md`
- 참고 자료: 사용자가 제공한 「명조 도구 사이트 소개 [2026.08]」 PDF

## 1. 설계 목표

데이터베이스는 공명자별 현재 빌드와 과거 빌드를 보존하고, 장착 에코 5개의 주옵션·부옵션을 정확하게 기록하는 것을 우선 목표로 한다.

추가로 다음 기능을 저장 구조에서 수용할 수 있도록 설계한다.

- 에코 스크린샷 OCR 결과 및 사용자 검토
- 에코 최적화 분석 결과
- 파티 구성 및 프리셋
- 시뮬레이션 계획과 사용자 입력 점수
- 백업 및 복구
- API/OCR/수동 입력별 데이터 출처 추적

SQLite 단일 파일을 기본 저장소로 사용한다. 게임 정적 데이터와 사용자 계정의 빌드 데이터는 분리한다.

## 2. 핵심 설계 원칙

1. **스냅샷 불변성**: 확정된 빌드는 수정하지 않는다. 변경이 생기면 새 스냅샷을 만든다.
2. **현재 빌드 포인터**: 현재 빌드는 별도 포인터 테이블이 가리킨다. 과거 빌드 중 하나를 현재로 되돌릴 수도 있다.
3. **필드별 출처**: API, OCR, 사용자 입력 중 어떤 방식으로 얻었는지 값마다 기록한다.
4. **미확인 값 구분**: 인식 실패와 실제 0을 구분한다. 알 수 없는 값은 NULL로 보존한다.
5. **정적 데이터와 사용자 데이터 분리**: 캐릭터/에코 카탈로그와 사용자의 빌드 기록을 분리한다.
6. **확장 가능한 스탯**: 스탯 종류를 코드 문자열로 저장해 게임 업데이트에 대응한다.
7. **삭제 최소화**: 기록 데이터는 기본적으로 물리 삭제보다 비활성화 또는 사용자 명시 삭제를 우선한다.

## 3. ERD 개요

```mermaid
erDiagram
    GAME_RESONATORS ||--o{ RESONATOR_BUILDS : has
    RESONATOR_BUILDS ||--o{ RESONATOR_STATS : contains
    RESONATOR_BUILDS ||--o{ ECHOES : equips
    ECHOES ||--o{ ECHO_STATS : has
    GAME_ECHOES ||--o{ ECHOES : identifies
    GAME_RESONATORS ||--o| CURRENT_BUILDS : current
    RESONATOR_BUILDS ||--o| CURRENT_BUILDS : points_to
    SCAN_SESSIONS ||--o{ SCAN_FIELD_RESULTS : produces
    SCAN_SESSIONS ||--o{ RESONATOR_BUILDS : may_create
    PARTY_PRESETS ||--o{ PARTY_MEMBERS : contains
    GAME_RESONATORS ||--o{ PARTY_MEMBERS : selected
    SIMULATION_PLANS ||--o{ SIMULATION_STEPS : contains
    PARTY_PRESETS ||--o{ SIMULATION_PLANS : uses
```

ERD는 핵심 관계를 나타낸다. 실제 SQLite FK 및 인덱스는 아래 표를 기준으로 구현한다.

## 4. 테이블 정의

### 4.1 게임 카탈로그

정적 카탈로그는 게임 업데이트에 따라 변경될 수 있는 기본 정보를 저장한다. 사용자 빌드 기록과 독립적으로 갱신한다.

#### `GameResonators`

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 내부 ID |
| GameKey | TEXT | UNIQUE, NOT NULL | 게임 내 공명자 식별 키 |
| Name | TEXT | NOT NULL | 표시 이름 |
| ElementKey | TEXT | NULL | 속성 키 |
| WeaponTypeKey | TEXT | NULL | 무기 유형 키 |
| PortraitAssetKey | TEXT | NULL | 허가된 리소스 또는 사용자 이미지 참조 |
| IsAvailable | INTEGER | NOT NULL | 현재 카탈로그 사용 여부 |
| UpdatedAt | TEXT | NOT NULL | 카탈로그 갱신 시각 |

캐릭터 레벨, 공명 체인 등 사용자별/빌드별 값은 이 테이블에 넣지 않는다.

#### `GameEchoes`

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 내부 ID |
| GameKey | TEXT | UNIQUE, NOT NULL | 게임 내 에코 식별 키 |
| Name | TEXT | NOT NULL | 표시 이름 |
| Cost | INTEGER | NULL | 기본 비용 |
| SetKey | TEXT | NULL | 세트 식별 키 |
| IconAssetKey | TEXT | NULL | 허가된 리소스 또는 사용자 이미지 참조 |
| IsAvailable | INTEGER | NOT NULL | 현재 사용 여부 |
| UpdatedAt | TEXT | NOT NULL | 갱신 시각 |

### 4.2 빌드 스냅샷

#### `ResonatorBuilds`

공명자 한 명의 특정 시점 빌드 헤더다. 이 레코드가 스냅샷의 기준이 된다.

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 빌드 ID |
| ResonatorId | INTEGER | FK → GameResonators.Id, NOT NULL | 대상 공명자 |
| CapturedAt | TEXT | NOT NULL | 수집 시각(UTC ISO 8601 권장) |
| GameVersion | TEXT | NULL | 확인 가능한 게임 버전 |
| CollectionMethod | TEXT | NOT NULL | API / OCR / Manual / Mixed |
| Status | TEXT | NOT NULL | Draft / NeedsReview / Confirmed / Rejected |
| UserNote | TEXT | NULL | 사용자 메모 |
| CreatedAt | TEXT | NOT NULL | 생성 시각 |

확정된 스냅샷은 불변으로 취급한다. 사용자가 값을 수정하면 기존 스냅샷을 수정하지 않고 새 스냅샷을 생성한다.

#### `CurrentBuilds`

공명자마다 현재 사용 중인 확정 빌드를 하나만 가리킨다.

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| ResonatorId | INTEGER | PK, FK → GameResonators.Id | 공명자 |
| BuildId | INTEGER | UNIQUE, FK → ResonatorBuilds.Id | 현재 빌드 |
| UpdatedAt | TEXT | NOT NULL | 포인터 변경 시각 |

현재 빌드 포인터는 확정된 빌드만 가리키도록 Application 계층에서 검증한다. 빌드 복원은 과거 스냅샷을 복제하거나 포인터를 변경하는 명시적 동작으로 처리한다.

### 4.3 공명자 스탯

#### `ResonatorStats`

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 스탯 ID |
| BuildId | INTEGER | FK → ResonatorBuilds.Id, NOT NULL | 소속 빌드 |
| StatKey | TEXT | NOT NULL | 예: ATK, HP, CRIT_RATE |
| NumericValue | REAL | NULL | 정규화된 숫자 |
| RawValue | TEXT | NULL | OCR/API 원본 표현 |
| Unit | TEXT | NULL | %, flat 등 |
| Source | TEXT | NOT NULL | API / OCR / Manual |
| Confidence | REAL | NULL | 0.0~1.0 |
| IsVerified | INTEGER | NOT NULL | 사용자 확인 여부 |
| VerifiedAt | TEXT | NULL | 확인 시각 |

제약: `UNIQUE(BuildId, StatKey)`

### 4.4 장착 에코

#### `Echoes`

각 빌드에 속하는 에코 한 개다. 슬롯은 1~5만 허용한다.

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 에코 인스턴스 ID |
| BuildId | INTEGER | FK → ResonatorBuilds.Id, NOT NULL | 소속 빌드 |
| SlotIndex | INTEGER | NOT NULL, CHECK 1~5 | 장착 슬롯 |
| GameEchoId | INTEGER | FK → GameEchoes.Id, NULL | 카탈로그 에코 |
| NameRaw | TEXT | NULL | 인식된 이름 원문 |
| Cost | INTEGER | NULL | 비용 |
| SetKey | TEXT | NULL | 세트 키 |
| Level | INTEGER | NULL | 강화 단계 |
| Source | TEXT | NOT NULL | API / OCR / Manual |
| Confidence | REAL | NULL | 인식 신뢰도 |
| IsVerified | INTEGER | NOT NULL | 사용자 확인 여부 |

제약: `UNIQUE(BuildId, SlotIndex)`

에코가 없는 슬롯은 레코드를 만들지 않는다. 에코 5개가 모두 존재해야 하는지는 스캔 상태와 사용자 설정에 따라 검증한다. 부분 수집을 유효한 임시 결과로 보존할 수 있어야 한다.

#### `EchoStats`

주옵션과 부옵션을 동일 테이블에서 구분해 관리한다.

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 옵션 ID |
| EchoId | INTEGER | FK → Echoes.Id, NOT NULL | 소속 에코 |
| StatType | TEXT | NOT NULL | Main / Sub |
| StatKey | TEXT | NOT NULL | 스탯 키 |
| NumericValue | REAL | NULL | 정규화된 수치 |
| RawValue | TEXT | NULL | 원본 문자열 |
| Unit | TEXT | NULL | %, flat 등 |
| DisplayOrder | INTEGER | NOT NULL | 화면 표시 순서 |
| Source | TEXT | NOT NULL | API / OCR / Manual |
| Confidence | REAL | NULL | 인식 신뢰도 |
| IsVerified | INTEGER | NOT NULL | 사용자 확인 여부 |

인덱스: `(EchoId, StatType, DisplayOrder)`

주옵션은 에코당 최대 1개로 Application 계층에서 검증한다. 부옵션 개수는 고정하지 않는다. 부옵션 중복 가능 여부와 실제 허용 규칙은 게임 데이터 검증 후 도메인 규칙으로 확정한다.

### 4.5 스캔 및 OCR 이력

#### `ScanSessions`

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 스캔 세션 ID |
| StartedAt | TEXT | NOT NULL | 시작 시각 |
| CompletedAt | TEXT | NULL | 종료 시각 |
| Mode | TEXT | NOT NULL | Manual / Assisted |
| Provider | TEXT | NOT NULL | API / OCR / Mixed |
| Status | TEXT | NOT NULL | Running / Completed / Failed / Cancelled |
| TargetResonatorId | INTEGER | FK → GameResonators.Id, NULL | 대상 공명자 |
| CreatedBuildId | INTEGER | FK → ResonatorBuilds.Id, NULL | 생성된 빌드 |
| ErrorCode | TEXT | NULL | 오류 코드 |
| ErrorMessage | TEXT | NULL | 사용자 표시용 오류 |

#### `ScanFieldResults`

필드 단위로 인식 결과를 남긴다. OCR 검토 화면에서 원본과 정규화 값을 비교하는 데 사용한다.

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 결과 ID |
| ScanSessionId | INTEGER | FK → ScanSessions.Id, NOT NULL | 스캔 세션 |
| EntityType | TEXT | NOT NULL | Resonator / Echo |
| EntityKey | TEXT | NULL | 슬롯 번호 또는 엔티티 키 |
| FieldKey | TEXT | NOT NULL | 필드 키 |
| RawValue | TEXT | NULL | OCR/API 원본 |
| ParsedValue | TEXT | NULL | 파싱 결과 |
| Confidence | REAL | NULL | 신뢰도 |
| ReviewStatus | TEXT | NOT NULL | Pending / Accepted / Corrected / Rejected |
| ReviewedAt | TEXT | NULL | 검토 시각 |

스크린샷 원본을 기본적으로 영구 저장하지 않는다. 디버깅용 이미지 보관 기능을 추가할 경우 사용자 동의, 저장 위치, 자동 삭제 기간을 설정으로 제공한다.

### 4.6 파티 프리셋 확장

PDF의 매트릭스 파티 플래너처럼 사용자가 보유/등록한 공명자를 조합하고 프리셋을 저장할 수 있도록 선택적인 확장 테이블을 둔다.

#### `PartyPresets`

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 프리셋 ID |
| Name | TEXT | NOT NULL | 프리셋 이름 |
| Description | TEXT | NULL | 설명 |
| CreatedAt | TEXT | NOT NULL | 생성 시각 |
| UpdatedAt | TEXT | NOT NULL | 수정 시각 |

#### `PartyMembers`

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 멤버 ID |
| PartyPresetId | INTEGER | FK → PartyPresets.Id, NOT NULL | 소속 프리셋 |
| SlotIndex | INTEGER | NOT NULL | 파티 위치 |
| ResonatorId | INTEGER | FK → GameResonators.Id, NOT NULL | 공명자 |
| BuildId | INTEGER | FK → ResonatorBuilds.Id, NULL | 사용할 빌드(선택) |

제약: `UNIQUE(PartyPresetId, SlotIndex)`, `UNIQUE(PartyPresetId, ResonatorId)`

파티 인원 제한과 실제 게임 파티 규칙은 도메인 정책에서 검증한다. 프리셋은 공명자 식별자를 참조하며, 캐릭터 카탈로그의 이미지 파일 자체를 복제하지 않는다.

### 4.7 시뮬레이션 기록 확장

PDF에 소개된 파티 투입 순서와 점수 기록을 위한 선택적 테이블이다. 실제 전투 계산 엔진을 의미하지 않으며, 사용자가 입력한 계획/점수를 보관하는 범위부터 시작한다.

#### `SimulationPlans`

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 계획 ID |
| PartyPresetId | INTEGER | FK → PartyPresets.Id, NULL | 참조 파티 (프리셋 삭제 시 NULL) |
| Name | TEXT | NOT NULL | 계획 이름 (1~80자) |
| CreatedAt | TEXT | NOT NULL | 생성 시각 |
| UpdatedAt | TEXT | NOT NULL | 마지막 수정 시각 |
| UserNote | TEXT | NULL | 메모 (최대 2000자) |

#### `SimulationSteps`

| 컬럼 | 타입 | 제약 | 설명 |
|---|---|---|---|
| Id | INTEGER | PK | 단계 ID |
| SimulationPlanId | INTEGER | FK → SimulationPlans.Id, NOT NULL | 소속 계획 |
| StepOrder | INTEGER | NOT NULL | 실행 순서 (1~20, 계획 내 연속·고유) |
| ResonatorId | INTEGER | FK → GameResonators.Id, NULL | 대상 공명자 (삭제 시 NULL) |
| UserEnteredScore | REAL | NULL | 사용자가 직접 입력한 점수 |
| UserNote | TEXT | NULL | 메모 (최대 1000자) |

제약: `UNIQUE(SimulationPlanId, StepOrder)`

게임 내부 값을 자동 조작하거나 읽는 기능은 이 스키마의 목적이 아니다. 시뮬레이션은 수동 계획과 기록부터 제공한다.

## 5. 인덱스 및 제약 조건

초기 필수 인덱스:

- `ResonatorBuilds(ResonatorId, CapturedAt DESC)`
- `ResonatorStats(BuildId, StatKey)` — UNIQUE 제약으로 대체 가능
- `Echoes(BuildId, SlotIndex)` — UNIQUE 제약
- `EchoStats(EchoId, StatType, DisplayOrder)`
- `ScanSessions(StartedAt DESC)`
- `ScanFieldResults(ScanSessionId, ReviewStatus)`
- `PartyMembers(PartyPresetId, SlotIndex)`

SQLite 외래 키 검사를 연결마다 활성화한다: `PRAGMA foreign_keys = ON;`

시간은 UTC ISO 8601 문자열로 저장하고 화면 표시 시 로컬 시간대로 변환한다. 불리언은 INTEGER 0/1로 저장한다.

## 6. 데이터 출처와 신뢰도 정책

출처 값은 다음 문자열로 통일한다.

- `OfficialApi`: 공식 문서와 이용 조건이 확인된 API
- `Ocr`: 화면 OCR
- `Manual`: 사용자 직접 입력 또는 수정
- `Imported`: 사용자가 가져온 파일

비공식 API를 공식 API로 표시하지 않는다. 채택이 검토된 별도 공급자는 출처를 구분해 추가한다.

Confidence는 OCR 엔진 또는 공급자가 실제 신뢰도를 제공하는 경우에만 기록한다. 임의로 1.0을 부여하지 않는다. 사용자 검증 여부는 신뢰도와 별도 필드로 관리한다.

## 7. 저장 트랜잭션 흐름

1. ScanSession을 생성한다.
2. API/OCR/수동 입력으로 얻은 필드 결과를 ScanFieldResults에 기록한다.
3. 파싱 및 정규화 결과를 사용자 검토 화면에 제공한다.
4. 사용자가 확정하면 하나의 트랜잭션에서 ResonatorBuilds, ResonatorStats, Echoes, EchoStats를 저장한다.
5. 모든 필수 검증이 통과하면 스냅샷 상태를 Confirmed로 변경한다.
6. CurrentBuilds 포인터를 새 빌드로 갱신한다.
7. 실패하면 트랜잭션 전체를 롤백하고 ScanSession에는 실패 정보를 남긴다.

부분 인식 결과는 Draft 또는 NeedsReview 상태로 보존할 수 있지만 CurrentBuilds를 변경하지 않는다.

## 8. 백업 및 복구

- 앱 데이터 폴더와 DB 파일 위치를 분리해 관리한다.
- 백업은 SQLite Online Backup API 또는 연결을 안전하게 닫은 뒤 일관된 복사 방식으로 수행한다.
- 스키마 업그레이드가 필요한 기존 DB는 마이그레이션 전에 SQLite Online Backup API로 같은 폴더에 자동 백업(`<dbname>-pre-migration-v{버전}-yyyyMMdd-HHmmss-{난수}.db`)을 만들고, 무결성·외래 키 검증에 성공한 경우에만 업그레이드를 진행한다. 신규 DB와 이미 최신 버전인 DB는 백업을 만들지 않는다.
- 백업 파일에는 스키마 버전과 앱 버전을 메타데이터로 기록한다.
- 복원 전 현재 DB를 자동 백업한다.
- 복원 파일의 무결성과 지원 가능한 스키마 버전을 확인한다.
- JSON 내보내기는 교환/이동 목적, SQLite 백업은 전체 복원 목적으로 구분한다.
- 이미지 파일은 DB에 대용량 바이너리로 넣지 않고 관리되는 파일 경로 또는 asset key로 참조한다.

## 9. 마이그레이션 정책

- `SchemaMigrations` 테이블로 적용된 마이그레이션 버전을 관리한다.
- 각 마이그레이션은 순서대로 한 번만 실행한다.
- 마이그레이션 시작 전 DB 백업을 수행한다. 현재 구현은 업그레이드가 필요한 기존 DB에 대해 마이그레이션 전 자동 백업을 생성하며, 백업 생성·검증이 실패하면 마이그레이션을 시작하지 않는다.
- 실패 시 트랜잭션을 롤백하고 앱 실행을 중단하거나 읽기 전용 복구 안내를 표시한다.
- 기존 WinForms 데이터가 있다면 원본 DB를 보존한 채 별도 변환 작업으로 가져온다.
- 원본 데이터의 의미를 확인하지 못한 필드는 임의로 변환하지 않고 가져오기 보고서에 남긴다.

## 10. 구현된 마이그레이션 상태

| 버전 | 내용 | 상태 |
|---|---|---|
| 1 | 공명자 카탈로그 및 마이그레이션 이력 | 구현 |
| 2 | 빌드 스냅샷, 에코, 스캔 세션 테이블 | 구현 |
| 3 | 확정 빌드에 속한 에코와 에코 옵션의 INSERT/UPDATE/DELETE 차단 트리거 | 구현 |
| 4 | 슬롯 교체 시 Draft 에코 옵션 cascade delete 허용, Confirmed 옵션 직접 삭제 차단 | 구현 |\n| 5 | 기존 WinForms 데이터 가져오기 매핑 | 구현 |\n| 6 | 에코 보관함 및 보관함 옵션 | 구현 |

버전 3은 기존 버전 2 데이터에 테이블을 다시 만들지 않고 보호 트리거만 추가한다. 버전 4는 슬롯 교체 시 Draft 에코 옵션의 cascade delete가 정상 동작하도록 삭제 트리거를 보완한다. 빌드 확정 트랜잭션은 확정 상태로 바꾸기 전에 에코 및 에코 옵션을 검증 처리한다.

## 11. 구현 순서

### DB 1차 구현
1. SchemaMigrations
2. GameResonators / GameEchoes
3. ResonatorBuilds / CurrentBuilds
4. ResonatorStats
5. Echoes / EchoStats
6. ScanSessions / ScanFieldResults
7. 백업 및 복원

### 후속 기능 구현
1. PartyPresets / PartyMembers
2. SimulationPlans / SimulationSteps
3. 에코 최적화 결과 저장 정책
4. 통계/확률 계산용 게임 규칙 데이터 버전 관리

에코 최적화와 부옵션 확률 계산은 먼저 순수 계산 로직으로 구현하고, 사용자가 저장을 요청한 분석 결과만 별도 결과 테이블에 보존한다. 계산 규칙과 게임 버전을 함께 기록해야 과거 결과를 해석할 수 있다.

## 12. 구현 전 검증 항목

- 게임에서 실제로 확인 가능한 스탯 키와 단위 목록
- 에코 주옵션/부옵션의 실제 허용 규칙
- 에코 세트 및 비용 데이터의 출처와 갱신 방법
- 공명자 성장 정보 중 빌드 스냅샷에 포함할 범위
- 기존 SQLite DB의 테이블 및 데이터 변환 필요성
- 사용자 이미지/게임 리소스의 배포 권리
- 파티 인원/슬롯 및 시뮬레이션 단계의 실제 요구사항

---

이 문서는 초기 논리 스키마다. 실제 CREATE TABLE 문과 EF/SQLite 매핑은 기존 저장소의 데이터 구조를 확인하고 마이그레이션 경로를 확정한 뒤 구현한다.
