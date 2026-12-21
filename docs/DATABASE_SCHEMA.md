# SQLite 상세 스키마 및 마이그레이션 설계

- 문서 버전: 0.1
- 작성일: 2026-12-10
- 상태: 구현 기준 초안
- 기준: `DATABASE_DESIGN.md`, `FUNCTIONAL_SPEC.md`, 기존 `src/WuwaScanner/Data/Database.cs`

## 1. 설계 결정

- 새 WPF 앱은 별도 SQLite 데이터베이스를 사용한다.
- 기존 WinForms DB 파일은 원본 보존 후 명시적 가져오기 기능으로 변환한다.
- 기존 DB의 `resonators`, `stats`, `scan_history`, `settings` 테이블은 현재값/스캔 이력 구조다.
- 기존 `scan_history`는 과거 전체 빌드 스냅샷이 아니므로 과거 스냅샷을 재구성하지 않는다.
- 신규 스키마는 확정 빌드를 불변 스냅샷으로 저장한다.
- SQLite `PRAGMA user_version`과 `SchemaMigrations`를 함께 사용한다. 두 값은 마이그레이션 트랜잭션 안에서 동기화한다.

## 2. 스키마 버전

| 버전 | 내용 |
|---|---|
| 0 | 신규/기존 DB |
| 1 | 공명자 카탈로그 |
| 2 | 빌드 스냅샷, 스탯, 에코, 스캔 테이블 및 무결성 트리거 |
| 4 | 에코 편집 가능 빌드의 슬롯 교체 시 부속 스탯 cascade 정리 |
| 5 | 기존 WinForms 이관 매핑 |
| 6 | 독립 에코 보관함 |
| 7 | OCR 필드 단위 저장 |
| 8 | 출시 공명자 기본 카탈로그 |
| 9 | 공명자 출시일 |
| 10 | 파티 프리셋 및 3인 슬롯 |
| 11 | 시뮬레이션 계획 및 단계별 사용자 점수 |

현재 WPF 코드는 버전 1~11 마이그레이션을 순차 적용하며, 신규 DB와 기존 DB 모두 최신 버전 11로 초기화한다. 버전 11에서 시뮬레이션 계획과 단계를 로컬에 저장한다.

## 3. SQLite 초기화 규칙

앱은 DB 연결을 열 때마다 다음을 적용한다.

```sql
PRAGMA foreign_keys = ON;
PRAGMA busy_timeout = 10000;
```

DB 생성 시:
```sql
PRAGMA journal_mode = WAL;
PRAGMA synchronous = NORMAL;
```

시간은 UTC ISO 8601 문자열, bool은 INTEGER 0/1로 저장한다. 날짜 문자열은 앱 코드에서 UTC로 생성하고 화면에서 로컬 시간으로 변환한다.

## 4. Version 1 — 공명자 카탈로그

현재 구현된 migration 1은 아래 SchemaMigrations 및 GameResonators 테이블과 이름 인덱스를 생성한다.

## 5. Version 2 — 빌드/에코/스캔 테이블

아래 DDL은 migration 2의 테이블 정의를 설명한다. 실제 migration은 앱의 DatabaseInitializer에서 실행한다.



```sql
CREATE TABLE IF NOT EXISTS SchemaMigrations (
    Version INTEGER PRIMARY KEY,
    Name TEXT NOT NULL,
    AppliedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS GameResonators (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    GameKey TEXT NOT NULL UNIQUE,
    Name TEXT NOT NULL,
    ElementKey TEXT,
    WeaponTypeKey TEXT,
    PortraitAssetKey TEXT,
    IsAvailable INTEGER NOT NULL DEFAULT 1 CHECK (IsAvailable IN (0, 1)),
    UpdatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS GameEchoes (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    GameKey TEXT NOT NULL UNIQUE,
    Name TEXT NOT NULL,
    Cost INTEGER CHECK (Cost IS NULL OR Cost >= 0),
    SetKey TEXT,
    IconAssetKey TEXT,
    IsAvailable INTEGER NOT NULL DEFAULT 1 CHECK (IsAvailable IN (0, 1)),
    UpdatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ResonatorBuilds (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ResonatorId INTEGER NOT NULL REFERENCES GameResonators(Id) ON DELETE RESTRICT,
    CapturedAt TEXT NOT NULL,
    GameVersion TEXT,
    Level INTEGER CHECK (Level IS NULL OR Level >= 1),
    Ascension INTEGER CHECK (Ascension IS NULL OR Ascension >= 0),
    ResonanceChain INTEGER CHECK (ResonanceChain IS NULL OR ResonanceChain >= 0),
    CollectionMethod TEXT NOT NULL CHECK (CollectionMethod IN ('OfficialApi','Ocr','Manual','Mixed','Imported')),
    Status TEXT NOT NULL CHECK (Status IN ('Draft','NeedsReview','Confirmed','Rejected')),
    UserNote TEXT,
    CreatedAt TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS IX_ResonatorBuilds_Resonator_Captured
ON ResonatorBuilds(ResonatorId, CapturedAt DESC, Id DESC);

CREATE TABLE IF NOT EXISTS CurrentBuilds (
    ResonatorId INTEGER PRIMARY KEY REFERENCES GameResonators(Id) ON DELETE CASCADE,
    BuildId INTEGER NOT NULL UNIQUE REFERENCES ResonatorBuilds(Id) ON DELETE RESTRICT,
    UpdatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ResonatorStats (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    BuildId INTEGER NOT NULL REFERENCES ResonatorBuilds(Id) ON DELETE CASCADE,
    StatKey TEXT NOT NULL,
    NumericValue REAL,
    RawValue TEXT,
    Unit TEXT,
    Source TEXT NOT NULL CHECK (Source IN ('OfficialApi','Ocr','Manual','Imported')),
    Confidence REAL CHECK (Confidence IS NULL OR (Confidence >= 0 AND Confidence <= 1)),
    IsVerified INTEGER NOT NULL DEFAULT 0 CHECK (IsVerified IN (0, 1)),
    VerifiedAt TEXT,
    UNIQUE(BuildId, StatKey)
);

CREATE TABLE IF NOT EXISTS Echoes (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    BuildId INTEGER NOT NULL REFERENCES ResonatorBuilds(Id) ON DELETE CASCADE,
    SlotIndex INTEGER NOT NULL CHECK (SlotIndex BETWEEN 1 AND 5),
    GameEchoId INTEGER REFERENCES GameEchoes(Id) ON DELETE SET NULL,
    NameRaw TEXT,
    Cost INTEGER CHECK (Cost IS NULL OR Cost >= 0),
    SetKey TEXT,
    Level INTEGER CHECK (Level IS NULL OR Level >= 0),
    Source TEXT NOT NULL CHECK (Source IN ('OfficialApi','Ocr','Manual','Imported')),
    Confidence REAL CHECK (Confidence IS NULL OR (Confidence >= 0 AND Confidence <= 1)),
    IsVerified INTEGER NOT NULL DEFAULT 0 CHECK (IsVerified IN (0, 1)),
    UNIQUE(BuildId, SlotIndex)
);

CREATE TABLE IF NOT EXISTS EchoStats (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    EchoId INTEGER NOT NULL REFERENCES Echoes(Id) ON DELETE CASCADE,
    StatType TEXT NOT NULL CHECK (StatType IN ('Main','Sub')),
    StatKey TEXT NOT NULL,
    NumericValue REAL,
    RawValue TEXT,
    Unit TEXT,
    DisplayOrder INTEGER NOT NULL DEFAULT 0 CHECK (DisplayOrder >= 0),
    Source TEXT NOT NULL CHECK (Source IN ('OfficialApi','Ocr','Manual','Imported')),
    Confidence REAL CHECK (Confidence IS NULL OR (Confidence >= 0 AND Confidence <= 1)),
    IsVerified INTEGER NOT NULL DEFAULT 0 CHECK (IsVerified IN (0, 1))
);

CREATE INDEX IF NOT EXISTS IX_EchoStats_Echo_Type_Order
ON EchoStats(EchoId, StatType, DisplayOrder);

CREATE TABLE IF NOT EXISTS ScanSessions (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    StartedAt TEXT NOT NULL,
    CompletedAt TEXT,
    Mode TEXT NOT NULL CHECK (Mode IN ('Manual','Assisted')),
    Provider TEXT NOT NULL CHECK (Provider IN ('OfficialApi','Ocr','Mixed','Manual','Import')),
    Status TEXT NOT NULL CHECK (Status IN ('Running','Completed','Failed','Cancelled')),
    TargetResonatorId INTEGER REFERENCES GameResonators(Id) ON DELETE SET NULL,
    CreatedBuildId INTEGER REFERENCES ResonatorBuilds(Id) ON DELETE SET NULL,
    ErrorCode TEXT,
    ErrorMessage TEXT
);

CREATE INDEX IF NOT EXISTS IX_ScanSessions_StartedAt
ON ScanSessions(StartedAt DESC);

CREATE TABLE IF NOT EXISTS ScanFieldResults (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ScanSessionId INTEGER NOT NULL REFERENCES ScanSessions(Id) ON DELETE CASCADE,
    EntityType TEXT NOT NULL CHECK (EntityType IN ('Resonator','Echo')),
    EntityKey TEXT,
    FieldKey TEXT NOT NULL,
    RawValue TEXT,
    ParsedValue TEXT,
    Confidence REAL CHECK (Confidence IS NULL OR (Confidence >= 0 AND Confidence <= 1)),
    Source TEXT NOT NULL CHECK (Source IN ('OfficialApi','Ocr','Manual','Imported')),
    ReviewStatus TEXT NOT NULL CHECK (ReviewStatus IN ('Pending','Accepted','Corrected','Rejected')),
    ReviewedAt TEXT
);

CREATE INDEX IF NOT EXISTS IX_ScanFieldResults_Session_Review
ON ScanFieldResults(ScanSessionId, ReviewStatus);
```

## 6. 추가 무결성 트리거

현재 빌드 포인터가 같은 공명자의 확정 빌드만 가리키도록 DB 레벨에서도 보호한다.

```sql
CREATE TRIGGER IF NOT EXISTS TR_CurrentBuilds_ValidateInsert
BEFORE INSERT ON CurrentBuilds
BEGIN
    SELECT CASE WHEN NOT EXISTS (
        SELECT 1
        FROM ResonatorBuilds b
        WHERE b.Id = NEW.BuildId
          AND b.ResonatorId = NEW.ResonatorId
          AND b.Status = 'Confirmed'
    ) THEN RAISE(ABORT, 'Current build must reference a confirmed build of the same resonator') END;
END;

CREATE TRIGGER IF NOT EXISTS TR_CurrentBuilds_ValidateUpdate
BEFORE UPDATE OF ResonatorId, BuildId ON CurrentBuilds
BEGIN
    SELECT CASE WHEN NOT EXISTS (
        SELECT 1
        FROM ResonatorBuilds b
        WHERE b.Id = NEW.BuildId
          AND b.ResonatorId = NEW.ResonatorId
          AND b.Status = 'Confirmed'
    ) THEN RAISE(ABORT, 'Current build must reference a confirmed build of the same resonator') END;
END;

CREATE TRIGGER IF NOT EXISTS TR_ConfirmedBuilds_NoUpdate
BEFORE UPDATE ON ResonatorBuilds
WHEN OLD.Status = 'Confirmed'
BEGIN
    SELECT RAISE(ABORT, 'Confirmed builds are immutable');
END;

CREATE TRIGGER IF NOT EXISTS TR_ConfirmedBuilds_NoDelete
BEFORE DELETE ON ResonatorBuilds
WHEN OLD.Status = 'Confirmed'
BEGIN
    SELECT RAISE(ABORT, 'Confirmed builds cannot be deleted');
END;
```

Confirmed 스냅샷을 수정하려면 새 Draft를 생성해야 한다. 사용자가 기록 삭제를 명시적으로 요청하는 개인정보/데이터 삭제 기능은 별도 설계가 필요하며, 이 트리거 정책과 충돌하지 않도록 관리자 수준의 명시적 삭제 절차를 따로 마련해야 한다.

## 7. Version 3 — 파티 프리셋

```sql
CREATE TABLE IF NOT EXISTS PartyPresets (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL,
    Description TEXT,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS PartyMembers (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PartyPresetId INTEGER NOT NULL REFERENCES PartyPresets(Id) ON DELETE CASCADE,
    SlotIndex INTEGER NOT NULL CHECK (SlotIndex >= 1),
    ResonatorId INTEGER NOT NULL REFERENCES GameResonators(Id) ON DELETE RESTRICT,
    BuildId INTEGER REFERENCES ResonatorBuilds(Id) ON DELETE SET NULL,
    UNIQUE(PartyPresetId, SlotIndex),
    UNIQUE(PartyPresetId, ResonatorId)
);
```

실제 파티 슬롯 수는 게임 데이터/요구사항을 확인한 뒤 CHECK 제약으로 고정한다.

## 8. Version 11 — 시뮬레이션 계획

```sql
CREATE TABLE IF NOT EXISTS SimulationPlans (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PartyPresetId INTEGER REFERENCES PartyPresets(Id) ON DELETE SET NULL,
    Name TEXT NOT NULL CHECK (length(trim(Name)) BETWEEN 1 AND 80),
    UserNote TEXT,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS IX_SimulationPlans_UpdatedAt
ON SimulationPlans(UpdatedAt DESC, Id DESC);

CREATE INDEX IF NOT EXISTS IX_SimulationPlans_PartyPreset
ON SimulationPlans(PartyPresetId);

CREATE TABLE IF NOT EXISTS SimulationSteps (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    SimulationPlanId INTEGER NOT NULL REFERENCES SimulationPlans(Id) ON DELETE CASCADE,
    StepOrder INTEGER NOT NULL CHECK (StepOrder BETWEEN 1 AND 20),
    ResonatorId INTEGER REFERENCES GameResonators(Id) ON DELETE SET NULL,
    UserEnteredScore REAL,
    UserNote TEXT,
    UNIQUE(SimulationPlanId, StepOrder)
);

CREATE INDEX IF NOT EXISTS IX_SimulationSteps_Resonator
ON SimulationSteps(ResonatorId);
```

이 테이블은 사용자가 작성한 계획과 점수 기록만 저장한다. 게임 내 전투 상태를 읽거나 조작하지 않는다.
Application 계층은 계획 이름(1~80자), 단계 1~20개, 1번부터 연속된 단계 순서, 유한한 숫자 점수, 메모 길이를 검증하고, 저장소는 파티 프리셋·공명자 참조와 단계 교체를 단일 트랜잭션으로 처리한다.
파티 프리셋이나 공명자가 삭제되어도 계획과 점수는 보존되며 연결된 참조만 NULL로 해제된다. 백업/복원 검증은 스키마 버전 11과 `SimulationPlans`, `SimulationSteps` 테이블을 필수로 확인한다.

## 9. 기존 WinForms DB 가져오기

기존 DB는 `PRAGMA user_version=1`이며 다음 테이블을 사용한다.

- `resonators`: 공명자 기본 정보와 최신 성장 정보
- `stats`: 공명자별 최신 스탯
- `scan_history`: 성공/실패 스캔 이력과 OCR 원문/추출 JSON
- `settings`: 앱 설정

### 8.1 가져오기 절차

1. 원본 DB 파일을 변경하지 않는 읽기 전용 모드로 연다.
2. 원본 DB의 `PRAGMA integrity_check` 결과를 확인한다.
3. 대상 WPF DB의 자동 백업을 생성한다.
4. 기존 공명자를 GameResonators에 매핑한다. 원본 key를 GameKey로 보존하되 중복 충돌은 보고서로 남긴다.
5. 각 기존 공명자마다 현재 값 기준 Imported 빌드 초안을 만든다.
6. 기존 stats를 해당 초안의 ResonatorStats로 복사한다.
7. 스탯 출처는 원본 source를 보존 가능한 범위에서 Imported/Manual/Ocr로 매핑한다. 원본 문자열은 RawValue에 보존한다.
8. 빌드 값 검증을 마친 경우에만 Confirmed 처리하고 CurrentBuilds를 연결한다. 검증이 불가능하면 NeedsReview로 둔다.
9. scan_history는 새 ScanSessions로 가져오거나 원본 이력 JSON으로 별도 보관한다. 과거 이력으로 과거 에코/스탯 스냅샷을 만들어내지 않는다.
10. 설정은 지원되는 키만 변환하고 미지원 키는 가져오기 보고서에 기록한다.

### 8.2 가져오지 않는 데이터

- 과거 시점의 완전한 빌드 상태를 추정하지 않는다.
- OCR 이미지가 존재하지 않거나 원본 경로가 유효하지 않으면 이미지 자체를 복원하지 않는다.
- 원본 데이터의 의미가 불명확한 필드는 임의 변환하지 않는다.

### 8.3 중복 실행 방지

가져오기 작업은 ImportBatch ID 및 원본 레코드 식별자를 기록해 같은 원본을 반복 가져오더라도 중복 생성되지 않도록 한다. 사용자가 재가져오기를 선택하면 미리보기에서 충돌 정책을 선택하게 한다.

## 10. 마이그레이션 실행 절차

각 버전 migration은 하나의 SQLite 트랜잭션으로 실행한다.

1. DB 연결 및 FK 활성화
2. 현재 user_version 읽기
3. SchemaMigrations 확인
4. 다음 버전의 DDL 실행
5. SchemaMigrations 기록
6. PRAGMA user_version 갱신
7. 커밋
8. PRAGMA foreign_key_check 및 integrity_check 실행

오류 시 전체 롤백하고 앱은 DB를 읽기 전용 복구 안내 상태로 진입한다. 마이그레이션 전 백업은 별도 파일로 완료되어야 한다.

## 11. 테스트해야 할 무결성 조건

- 한 빌드에는 같은 StatKey가 중복될 수 없다.
- 한 빌드의 Echo SlotIndex는 1~5이며 중복될 수 없다.
- 현재 빌드는 같은 공명자의 Confirmed 빌드여야 한다.
- Confirmed 빌드는 일반 편집/삭제 경로로 변경할 수 없다.
- Confidence는 NULL 또는 0~1이다.
- 미인식 값은 0이 아니라 NULL로 보존한다.
- FK 위반은 저장 전에 차단된다.
- 저장 중 오류가 나면 빌드/옵션/현재 포인터가 전부 롤백된다.
- 기존 DB 가져오기는 원본 파일을 변경하지 않는다.


## 6. Version 8 — 출시 공명자 카탈로그

- GameResonators.Rarity에 4성/5성 등급을 저장한다.
- 2026-12-15 기준 버전 3.8까지 출시된 플레이어블 공명자 58명을 기본 등록한다(5성 46명, 4성 12명).
- 방랑자는 속성 변경이 가능한 단일 공명자로 관리한다. 속성별 변형을 별도 캐릭터로 중복 등록하지 않는다.
- GameKey는 wuwa:<영문 ID> 형식으로 고정해 재초기화 및 업그레이드 시 중복 삽입을 방지한다.
- 기존 수동 등록 및 이관 데이터는 유지하며, 기본 카탈로그는 INSERT OR IGNORE로 추가한다.


## Version 9 — 공명자 출시일

공명자 카탈로그에 출시일(해당 버전 업데이트 기준)을 저장한다. 목록은 출시일 오름차순으로 정렬하며, 출시일이 없는 수동 등록 항목은 뒤에 표시한다. 날짜는 한국 서비스 버전 업데이트 날짜(YYYY-MM-DD)다.
