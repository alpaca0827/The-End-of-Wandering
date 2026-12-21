# The End of Wandering — 개발 로드맵

- 문서 버전: 0.1
- 작성일: 2026-12-10
- 기준 문서: `PROJECT_DESIGN.md`, `DATABASE_DESIGN.md`, `UI_DESIGN.md`

## 현재 진행 상태 — 2026-12-10

- [x] 기존 WinForms 프로젝트 및 SQLite 스키마 정적 확인
- [x] 기능 명세서 작성
- [x] API 1차 조사 문서 작성
- [x] SQLite 상세 스키마/마이그레이션 초안 작성
- [x] 테스트 계획 작성
- [x] 기존 WinForms와 분리된 WPF 프로젝트 추가
- [x] WPF 다크 대시보드 레이아웃 추가
- [x] SQLite 초기화 및 카탈로그 첫 마이그레이션 코드 추가
- [x] 공명자 수동 등록/목록 조회 기능 추가
- [x] MVP 구현 상태 문서 작성
- [ ] Windows에서 WPF 솔루션 빌드 및 실행 검증
- [ ] SQLite 통합 테스트 작성/실행
- [ ] 빌드/스탯/에코/스캔 테이블 추가 마이그레이션
- [x] Domain/Application/Infrastructure 프로젝트 분리 및 SQLite 저장소 구현 이동

WPF에는 공명자 수동 등록, 빌드/스탯/에코 입력 및 SQLite 저장 기반이 반영되어 있다. Domain/Application/Infrastructure 프로젝트가 분리되었으며, Windows CI와 사용자의 로컬 WPF 시작 검증을 통해 실행 기반을 확인했다. 상세 범위는 docs/MVP_IMPLEMENTATION_STATUS.md를 기준으로 한다.

---

## 진행 원칙

- 한 단계가 빌드 및 테스트 가능한 상태가 된 뒤 다음 단계로 이동한다.
- 기존 WinForms 동작 버전을 보존하고 WPF 전환은 별도 작업으로 진행한다.
- 공식 API가 확인되지 않은 상태에서는 OCR/수동 검토 경로를 우선 구현한다.
- 실제 게임 화면이나 계정에 영향을 주는 조작을 자동화하지 않는다.
- 각 단계 완료 시 문서, 테스트, 커밋을 함께 남긴다.

## Milestone 0 — 현재 저장소 기준선 확인

- [ ] 기본 브랜치, 디렉터리, 프로젝트 파일 확인
- [ ] 기존 솔루션 빌드 및 테스트 실행
- [ ] 현재 SQLite 스키마와 샘플 데이터 확인
- [ ] 기존 WinForms 실행 흐름 기록
- [ ] 현재 상태를 기준 커밋/태그로 보존
- [ ] 기존 OCR 샘플과 테스트 입력 확인

완료 조건: 기존 프로젝트의 빌드 가능 여부, 테스트 결과, DB 구조를 문서화한다.

## Milestone 1 — 솔루션 구조 및 WPF 진입점

- [x] `src/TheEndOfWandering.Domain` 생성
- [x] `src/TheEndOfWandering.Application` 생성
- [x] `src/TheEndOfWandering.Infrastructure` 생성
- [ ] `src/TheEndOfWandering.App` WPF 프로젝트 생성
- [x] `tests` 프로젝트 구성
- [x] 프로젝트 참조 방향 1차 구성 (Domain → Application → Infrastructure/WPF)
- [ ] 기본 WPF 창과 다크 테마 리소스 추가
- [ ] Debug/Release 빌드 검증

완료 조건: 기존 WinForms와 별개로 WPF 앱이 실행되고, Domain이 UI/DB/OCR 패키지에 의존하지 않는다.

## Milestone 2 — 도메인 모델 및 SQLite

- [ ] GameResonator / GameEcho 카탈로그 모델
- [ ] ResonatorBuild 및 CurrentBuild 모델
- [ ] ResonatorStat 모델
- [ ] Echo / EchoStat 모델
- [ ] ScanSession / ScanFieldResult 모델
- [ ] SQLite 스키마 마이그레이션
- [ ] 스냅샷 불변성 테스트
- [ ] 에코 슬롯 1~5 제약 테스트
- [ ] 백업/복원 테스트

완료 조건: 테스트에서 빌드 생성, 확정, 과거 기록 유지, 현재 빌드 포인터 변경이 검증된다.

## Milestone 3 — 기존 수집 로직 분리 및 연결

- [ ] 게임 창 탐색 코드를 Infrastructure로 이동
- [ ] 읽기 전용 화면 캡처 인터페이스 정리
- [ ] 화면 안정성 감지 서비스 분리
- [ ] OCR 엔진 인터페이스 정리
- [ ] 공명자 화면 분류/파서 테스트 작성
- [ ] 에코 화면 분류/파서 구현 및 테스트
- [ ] 필드별 원본/정규화/신뢰도 기록
- [ ] 사용자 검토 결과를 빌드로 저장

완료 조건: 실제 게임 조작 없이 캡처 입력에서 검토 가능한 스캔 결과가 생성되고 DB에 저장된다.

## Milestone 4 — 핵심 WPF 화면

- [ ] 사이드바 및 공통 테마
- [ ] 대시보드
- [ ] 공명자 도감
- [ ] 공명자 상세 및 스탯
- [ ] 장착 에코 5개 카드
- [ ] OCR 검토 화면
- [ ] 빌드 기록 및 비교
- [ ] 설정/백업 화면

완료 조건: 사용자가 UI에서 공명자를 찾고, 스캔 결과를 검토하고, 빌드 기록을 조회할 수 있다.

## Milestone 5 — API 조사 및 공급자

- [ ] 공식 API 문서/이용 조건 조사 결과 갱신
- [ ] 공식 API가 제공하는 필드만 계약으로 정의
- [ ] 인증/호출 제한/개인정보 검토
- [ ] 조건 충족 시 API Provider 구현
- [ ] OCR fallback 및 사용자 입력 경로 유지
- [ ] API/OCR 값 충돌 처리 테스트

완료 조건: 출처와 이용 조건이 확인된 API만 사용하며, API가 없어도 핵심 수집 기능이 작동한다.

## Milestone 6 — 에코 분석 도구

- [ ] 에코 데이터 카탈로그와 규칙 버전 관리
- [ ] 에코 옵션 정규화
- [ ] 목표 스탯 입력
- [ ] 에코 최적화 추천 계산
- [ ] 부옵션 확률 계산
- [ ] 계산 결과와 규칙 버전 표시
- [ ] 알려진 입력/기대 결과 테스트

완료 조건: 계산식과 게임 규칙 출처가 확인되고, 계산 결과를 사용자가 검토할 수 있다.

## Milestone 7 — 파티 및 시뮬레이션

- [ ] 파티 프리셋 CRUD
- [ ] 공명자 선택 및 슬롯 배치
- [ ] 프리셋 이미지 내보내기
- [ ] 시뮬레이션 계획
- [ ] 투입 순서 및 사용자 점수 기록
- [ ] 결과 이미지 내보내기

완료 조건: 파티와 계획이 로컬에 저장되고 다시 열 수 있다.

## Milestone 8 — 배포 및 품질

- [ ] Windows 설치 패키지
- [ ] 앱/DB 데이터 경로 분리
- [ ] 업데이트 및 DB 마이그레이션 복구 테스트
- [ ] 깨끗한 Windows 환경 설치 테스트
- [ ] DPI/해상도별 UI 테스트
- [ ] OCR 회귀 테스트
- [ ] 라이선스 및 비공식 도구 안내
- [ ] 이미지 리소스 권리 확인
- [ ] 로그 내보내기 및 사용자 지원 절차

완료 조건: 새 Windows 환경에서 설치, 실행, 백업, 업데이트, 제거가 검증된다.

## 바로 다음 작업

다음 작업은 Application 유스케이스/DTO를 추가하고 ViewModel의 저장소 직접 호출을 유스케이스 호출로 전환하는 것이다. 기존 WinForms 앱과 데이터는 계속 보존한다.


---

## 2026-12-14 후속 진행 — WPF 스캔 센터

- [x] 기존 읽기 전용 게임 창 캡처와 Tesseract OCR Provider를 WPF DI 구성에 연결
- [x] 스캔 화면 유형 선택 및 OCR 후보 검토 UI 추가
- [x] 공명자 상세 화면에서 검증된 스탯만 새 Ocr Draft로 복사
- [x] OCR Draft는 자동 확정하지 않고 사용자 검토 상태 유지
- [x] 캡처 실패, OCR 엔진 비가용, 정상 파싱 경로 통합 테스트 추가
- [x] 스캔 설계 문서 및 Windows 수동 체크리스트 갱신
- [ ] Windows CI 결과 확인
- [ ] 실제 Windows 게임 창 캡처 및 OCR UI 수동 검증
- [x] ScanSession/ScanFieldResults 저장소 연결 및 스캔 이력 UI (SQLite 영속화, 재실행 후 이력 조회)
- [x] 필드별 승인·수정·거부 처리와 검토 결과 반영 (Accepted/Corrected만 대상 공명자의 새 Draft로 복사)
- [ ] 에코 상세/장착 화면의 영역 기반 파싱 및 보관함 연결 (해상도별 실제 게임 캡처 검증 필요)
- [x] Windows CI: WPF/WinForms 빌드 및 SQLite/WinForms 자체 테스트 통과 (2026-12-14, run 49273425789)
- [ ] 실제 Windows 게임 창 캡처, OCR 정확도, 스캔 이력 UI 수동 검증

PR: https://github.com/alpaca0827/The-End-of-Wandering/pull/3

실제 게임 창 캡처는 사용자가 실행한 Windows 환경에서 검증해야 하며, 자동화 테스트는 캡처/OCR 유스케이스의 성공·실패 경계를 확인한다.


---

## 2026-12-15 후속 개발 진행

아래 항목은 현재 Draft PR에서 구현 및 CI 검증 중인 변경 사항이다. 아직 병합된 기능으로 간주하지 않는다.

- [x] OCR 블록별 좌표 유무를 고려한 라벨/값 연결 보완 — [PR #20](https://github.com/alpaca0827/The-End-of-Wandering/pull/20), CI 통과
- [x] WPF 기본 데이터 경로와 `--data-directory` 시작 옵션 정리 — [PR #22](https://github.com/alpaca0827/The-End-of-Wandering/pull/22), CI 통과
- [x] WPF 설정 화면에 데이터/DB/로그 경로 표시 및 폴더 열기 — [PR #24](https://github.com/alpaca0827/The-End-of-Wandering/pull/24), CI 통과
- [x] 순환 진단 로그만 포함하는 ZIP 내보내기와 개인정보 안내 — [PR #26](https://github.com/alpaca0827/The-End-of-Wandering/pull/26), CI 통과
- [ ] 에코 OCR 라벨/값을 정규화된 `EchoStatInput`으로 변환하는 도메인 규칙 — [PR #28](https://github.com/alpaca0827/The-End-of-Wandering/pull/28), CI 확인 중
- [ ] 설정 화면의 클립보드/탐색기/파일 대화상자 실제 Windows 상호작용 검증
- [ ] 실제 명조 화면 기반 OCR 인식 정확도 및 해상도별 수동 검증

실제 게임을 실행하지 않아도 가능한 도메인 규칙, 데이터 경로, 백업/진단 기능의 테스트를 우선 진행한다. Windows UI 상호작용 확인이 필요한 시점에만 로컬 실행을 요청한다.


### 2026-12-15 — 에코 OCR 정규화와 보관함 가져오기 연결

- [x] 검토된 OCR 필드의 원본 라벨과 원본 값으로 에코 스탯 정규화 규칙 실행
- [x] 알 수 없는 라벨, 숫자 파싱 실패, 저장된 스탯 키와 정규화 결과 불일치 거부
- [x] 주옵션/부옵션 표시 순서를 가져오기 시점에 일관되게 부여
- [x] 승인된 미확인 라벨의 보관함 가져오기 거부 통합 테스트 추가
- [x] Windows CI 결과 확인 — run 49511039511 성공

PR #30: https://github.com/alpaca0827/The-End-of-Wandering/pull/30


### 2026-12-15 — 빌드 비교 입력 검증 강화

- [x] 공명자 스탯 비교 입력의 null 항목, 빈 키, 대소문자 무시 중복 키, NaN/Infinity 거부
- [x] 에코 비교 입력의 null 항목, 1~5 범위 밖 슬롯, 중복 슬롯 거부
- [x] 에코 주옵션/부옵션의 빈 키와 비정상 숫자 값 검증
- [x] 기존 정상 비교 결과와 잘못된 입력 경계 통합 테스트 추가
- [x] Windows CI 결과 확인 — run 49511744931 성공

Issue #31: https://github.com/alpaca0827/The-End-of-Wandering/issues/31


- PR #32의 기반 브랜치를 에코 OCR 가져오기 수정 커밋으로 갱신했으며, 해당 기준으로 CI를 다시 실행한다.


- [x] 에코 비교에서 주옵션/부옵션 간 중복 스탯 키와 부옵션 간 대소문자 무시 중복 키 거부


- [x] 빌드/에코 비교에서 스탯 키 앞뒤 공백을 제거한 뒤 매칭하도록 보완하고 회귀 테스트 추가


- [x] 에코 비교에서 이름/코스트/레벨의 유효 범위를 검증하고 잘못된 메타데이터 회귀 테스트 추가


- [x] 빌드 메타데이터 비교 전 양쪽 기록의 레벨/돌파/공명 체인 범위를 검증하고 회귀 테스트 추가


### 2026-12-15 — 에코 주옵션/부옵션 키 검증 일관성

- [x] Domain 규칙에서 주옵션과 부옵션 사이의 대소문자 무시·공백 정규화 중복 키 거부
- [x] SQLite Repository에서 동일 검증을 저장 트랜잭션 시작 전 독립 수행
- [x] Application/Repository 회귀 테스트와 저장 실패 시 기존 슬롯 데이터 보존 테스트 추가
- [x] Windows CI 결과 확인 — run 49513379441 성공

Issue #33: https://github.com/alpaca0827/The-End-of-Wandering/issues/33


### 2026-12-15 — 에코 보관함 Repository 입력 검증

- [x] 보관함 단건 추가/수정에서 Domain 에코 규칙을 저장 트랜잭션 전에 재검증
- [x] 보관함 일괄 추가에서 모든 항목을 먼저 검증한 뒤 저장 시작
- [x] 유스케이스를 우회한 Repository 직접 호출의 중복 키 거부 테스트 추가
- [x] 일괄 추가 실패 시 부분 삽입 방지 및 수정 실패 시 기존 데이터 보존 테스트 추가
- [x] Windows CI 결과 확인 — run 49513465743 성공

Issue #35: https://github.com/alpaca0827/The-End-of-Wandering/issues/35


### 2026-12-15 — 스캔 검토 입력 검증 강화

- [x] 미확인/정의되지 않은 화면 유형의 스캔 세션 저장 거부
- [x] 필드 승인·수정·거부 작업에서 양수 ID 검증을 Application 경계로 통일
- [x] OCR 숫자 파서 재사용으로 전각 퍼센트와 공백이 포함된 수정 값 처리
- [x] 모호한 천 단위/소수점 값의 수정 거부 회귀 테스트 추가
- [ ] Windows CI 결과 확인

Issue #37: https://github.com/alpaca0827/The-End-of-Wandering/issues/37


### 2026-12-15 — WPF 애니메이션 프레임 제한 개선

- [x] 전체 WPF Timeline에 적용되던 40 FPS 전역 제한 제거
- [x] 화면 전환/내비게이션 애니메이션은 디스플레이 합성 주기에 맞춰 실행
- [x] 절차적 배경은 활성 상태 30 FPS, 비활성 상태 12 FPS로 독립 제한 유지
- [x] 배경의 캐시 레이어 및 최소화/언로드 시 렌더링 중단 동작 유지
- [ ] 실제 Windows 화면에서 애니메이션 부드러움과 CPU/GPU 사용량 확인

Issue #39: https://github.com/alpaca0827/The-End-of-Wandering/issues/39


### 2026-12-15 — SmoothScroll 이벤트 수명 관리

- [x] SmoothScroll 비활성화 시 마우스 휠 및 Unloaded 이벤트 핸들러 정리
- [x] ScrollViewer 언로드/비활성화 시 활성 GlideState를 정적 활성 목록에서 제거
- [x] 활성 스크롤이 없으면 CompositionTarget.Rendering 구독 즉시 해제
- [x] 언로드되거나 숨겨진 뷰어에 추가 ScrollToVerticalOffset 호출 방지
- [ ] Windows CI 결과 확인
- [ ] 화면 전환 중 스크롤 컨테이너가 제거되는 실제 UI 동작 확인

Issue #41: https://github.com/alpaca0827/The-End-of-Wandering/issues/41

### 2026-12-15 — 스캔 화면 유형 검증 경계 보완

- [x] Application 스캔 진입점에서 Unknown 및 정의되지 않은 화면 유형을 캡처/OCR 실행 전에 거부
- [x] OCR 파서에서도 정의되지 않은 enum 값 방어
- [x] 잘못된 화면 유형에 대해 캡처/OCR 호출 횟수가 0인지 통합 테스트 추가
- [x] Windows CI 결과 확인 — run 49519399276 성공

Issue #43: https://github.com/alpaca0827/The-End-of-Wandering/issues/43

### 2026-12-15 — OCR 메타데이터 방어

- [x] 잘못된 원점/크기/좌표 범위를 가진 OCR 영역을 공간 매칭에서 제외
- [x] 유한한 0~1 범위의 OCR 신뢰도만 후보에 보존
- [x] 분리 블록 및 한 줄 내 파싱 경로에 동일한 메타데이터 정규화 적용
- [x] 비정상 좌표와 NaN/Infinity/범위 밖 신뢰도 회귀 테스트 추가
- [x] Windows CI 결과 확인 — run 49520164078 성공

Issue #45: https://github.com/alpaca0827/The-End-of-Wandering/issues/45


### 2026-12-15 — 스캔 검토 이력 비동기 로딩 안정화

- [x] 이력 새로고침 시 선택 변경 이벤트와 명시적 호출로 중복 조회하던 검토 필드 로딩을 단일화
- [x] 사용자가 세션을 직접 선택할 때는 기존 자동 로딩 동작 유지
- [x] 백그라운드 로딩 실패를 기존 UI 오류 알림 경로로 전달
- [x] 이전 세션의 늦은 응답이 현재 선택 데이터를 덮어쓰지 않도록 세션 ID 검사 유지
- [x] Windows CI 결과 확인 — run 49522118769 성공

Issue #47: https://github.com/alpaca0827/The-End-of-Wandering/issues/47


### 2026-12-15 — 스캔 필드 검토 후 단일 새로고침

- [x] 승인·수정·거부 후 별도 필드 조회를 제거하고 이력 갱신 한 번으로 통합
- [x] 비동기 저장 전에 선택한 필드 ID와 수정 입력값을 캡처해 선택 변경에 따른 대상 혼선 방지
- [x] 이력 갱신 시 현재 선택된 세션을 유지
- [x] Windows CI 결과 확인 — run 49522336058 성공

Issue #49: https://github.com/alpaca0827/The-End-of-Wandering/issues/49


### 2026-12-15 — 빌드 비교 중복 조회 방지

- [x] 선택 빌드 변경 시 기본 비교 대상 설정 과정의 자동 조회를 일시 억제
- [x] 선택 빌드와 비교 대상 설정이 끝난 뒤 비교 데이터 단일 조회
- [x] 사용자가 비교 대상을 직접 변경하는 기존 자동 갱신 동작 유지
- [x] 선택 해제 시 불필요한 비교 조회 방지
- [x] Windows CI 결과 확인 — run 49522498011 성공

Issue #51: https://github.com/alpaca0827/The-End-of-Wandering/issues/51


### 2026-12-15 — 선택 빌드 상세 데이터 단일 조회

- [x] 선택 빌드 스탯/에코 슬롯 조회를 비교 데이터 로딩 흐름으로 통합
- [x] 선택 빌드 편집기 데이터와 비교 결과가 동일한 조회 결과를 사용하도록 정리
- [x] 비교 대상이 없을 때도 선택 빌드 상세 정보는 정상 로딩
- [x] 비동기 응답 후 선택 빌드/비교 대상 ID를 재확인해 오래된 응답 반영 방지
- [x] Windows CI 결과 확인 — run 49523610613 성공

Issue #53: https://github.com/alpaca0827/The-End-of-Wandering/issues/53


### CI 수정 메모 — 빌드 상세 로더 재사용

- [x] 빌드 선택 흐름의 통합 로딩 이후에도 저장·가져오기 등 다른 화면 작업에서 사용되는 기존 상세 로더를 유지
- [x] CI에서 발견된 누락 메서드 참조를 복구
- [ ] 수정 커밋의 Windows CI 재확인


### 2026-12-15 — 스캔 이력 오래된 응답 방지

- [x] 이력 조회마다 증가하는 요청 버전으로 최신 요청만 컬렉션과 선택 상태에 반영
- [x] 사용자가 조회 도중 세션을 직접 바꾸면 진행 중인 이력 응답을 무효화
- [x] 이력 새로고침이 자체적으로 선택 세션을 설정할 때는 요청 버전 유지
- [x] 기존 검토 필드 로딩의 세션 ID 보호 로직 유지
- [x] Windows CI 결과 확인 — run 49523751259 성공

Issue #56: https://github.com/alpaca0827/The-End-of-Wandering/issues/56


### 2026-12-15 — 에코 보관함 오래된 새로고침 응답 방지

- [x] 에코 보관함 조회마다 증가하는 요청 버전 추가
- [x] 최신 요청 결과만 보관함 컬렉션과 세트 필터 옵션에 반영
- [x] 기존 추가·수정·삭제·복원 이후 새로고침 호출 경로 유지
- [x] Windows CI 결과 확인

Issue #58: https://github.com/alpaca0827/The-End-of-Wandering/issues/58


### 2026-12-15 — 빌드 이력 오래된 새로고침 응답 방지

- [x] 빌드 이력 조회마다 증가하는 요청 버전 추가
- [x] 최신 요청이며 현재 선택 공명자와 일치하는 결과만 화면에 반영
- [x] 공명자 전환 시 기존 ID 검사와 생성·수정·복제·확정 후 새로고침 흐름 유지
- [x] Windows CI 결과 확인

Issue #60: https://github.com/alpaca0827/The-End-of-Wandering/issues/60


### 2026-12-15 — 스캔 검토 필드 오래된 응답 방지

- [x] 검토 필드 조회마다 요청 버전을 증가시켜 최신 요청 결과만 반영
- [x] 같은 세션에서 새로고침이 겹쳐도 이전 응답이 최신 필드 목록을 덮어쓰지 않도록 보호
- [x] 세션 선택 변경 시 진행 중인 필드 조회 무효화
- [x] 이전 요청에서 발생한 오류가 새 요청의 성공 이후 사용자에게 표시되지 않도록 보호
- [x] Windows CI 결과 확인

Issue #62: https://github.com/alpaca0827/The-End-of-Wandering/issues/62


### 2026-12-15 — 빌드 비교 오래된 응답 방지

- [x] 빌드 비교 요청마다 버전을 부여해 최신 요청만 상세/비교 컬렉션에 반영
- [x] 같은 빌드 ID로 되돌아오는 빠른 선택 변경(ABA)에서도 이전 응답 무효화
- [x] 대체된 비교 요청의 오류 알림 억제
- [x] Windows CI 결과 확인

Issue #64: https://github.com/alpaca0827/The-End-of-Wandering/issues/64


### 2026-12-15 — 스캔 시작 시 선택 정보 고정

- [x] 첫 비동기 작업 전에 화면 유형과 대상 공명자 ID를 스냅샷으로 보관
- [x] 캡처/OCR 실행과 스캔 세션 저장에 동일한 스냅샷 사용
- [x] 캡처 도중 화면 유형이나 공명자를 변경해도 결과 세션 메타데이터가 바뀌지 않도록 보호
- [x] Windows CI 결과 확인

Issue #66: https://github.com/alpaca0827/The-End-of-Wandering/issues/66


### 2026-12-15 — 공명자 목록 새로고침 오래된 응답 방지

- [x] 공명자 목록 조회마다 요청 버전을 부여해 최신 조회만 목록에 반영
- [x] 조회 중 사용자가 공명자 선택을 변경하면 진행 중인 목록 조회의 선택 덮어쓰기 방지
- [x] 대체된 목록 조회의 오류가 현재 상태 메시지를 덮어쓰지 않도록 보호
- [x] Windows CI 결과 확인

Issue #68: https://github.com/alpaca0827/The-End-of-Wandering/issues/68


### 2026-12-15 — 빌드 상세 독립 조회 오래된 응답 방지

- [x] 빌드 스탯/에코 상세 독립 조회에 각각 요청 버전 적용
- [x] 선택 빌드 변경 및 통합 비교 조회 시작 시 이전 상세 조회 무효화
- [x] 대체된 상세 조회의 결과와 오류 알림 억제
- [x] Windows CI 결과 확인

Issue #70: https://github.com/alpaca0827/The-End-of-Wandering/issues/70


### 2026-12-15 — 빌드 기록 새로고침의 오래된 오류 방지

- [x] 빌드 기록 조회 시작 시 대상 공명자 ID를 고정
- [x] 최신 요청이 아니거나 대상 공명자가 바뀐 요청의 오류 알림 억제
- [x] Windows CI 결과 확인

Issue #72: https://github.com/alpaca0827/The-End-of-Wandering/issues/72


### 2026-12-15 — 빌드 변경 작업의 공명자 선택 범위 보호

- [x] 빌드 기록 새로고침이 대상 공명자 ID를 명시적으로 받을 수 있도록 개선
- [x] OCR Draft 생성, 수동 Draft 생성, 메타데이터 저장, 복제, 확정 작업 시작 시 대상 공명자 ID 고정
- [x] 작업 중 공명자 선택이 바뀌면 이전 작업의 완료 후 UI 새로고침/선택/상태 변경을 건너뛰도록 보호
- [x] Windows CI 결과 확인

Issue #74: https://github.com/alpaca0827/The-End-of-Wandering/issues/74


### 2026-12-15 — 스캔/에코 라이브러리 새로고침의 오래된 오류 방지

- [x] 대체된 스캔 기록 조회의 실패를 호출자에게 전달하지 않도록 보호
- [x] 스캔 기록 갱신에 종속된 필드 조회도 기록/필드 요청 버전이 최신일 때만 오류 전달
- [x] 대체된 에코 라이브러리 조회 실패 억제
- [x] Windows CI 결과 확인

Issue #76: https://github.com/alpaca0827/The-End-of-Wandering/issues/76


### 2026-12-15 — 스캔 검토 작업의 세션 선택 범위 보호

- [x] 승인/수정/거부 작업 시작 시 대상 세션 ID를 고정
- [x] 작업 완료 후 처음 선택한 세션이 계속 선택된 경우에만 해당 세션 기록 새로고침
- [x] 에코 OCR 가져오기는 전역 보관함을 갱신하되, 세션/기존 보관함 선택이 바뀌었다면 새 항목 자동 선택을 건너뜀
- [x] Windows CI 결과 확인

Issue #78: https://github.com/alpaca0827/The-End-of-Wandering/issues/78


### 2026-12-15 — 스캔 완료 후 탐색 선택 유지

- [x] 스캔 시작 시 공명자와 기존 스캔 세션 선택을 함께 스냅샷
- [x] 탐색 컨텍스트가 그대로일 때만 새 스캔 세션을 자동 선택
- [x] 스캔 중 다른 세션으로 이동했다면 해당 세션을 유지하며 이력만 새로고침
- [x] 스캔 중 세션 선택을 해제했다면 완료 후 새 세션을 강제로 선택하지 않음
- [x] Windows CI 결과 확인

Issue #80: https://github.com/alpaca0827/The-End-of-Wandering/issues/80


### 2026-12-15 — 에코 보관함 비동기 작업의 선택 상태 보호

- [x] 에코 저장 완료 후 사용자가 다른 보관함 항목을 선택했다면 자동 선택 덮어쓰기 방지
- [x] 에코 수정 완료 후 기존 항목이 계속 선택된 경우에만 갱신된 항목 객체로 교체
- [x] 에코 삭제 완료 후 삭제 대상이 계속 선택된 경우에만 선택 해제
- [x] 장착 완료 메시지에 저장 시작 시점의 슬롯 번호 사용
- [x] Windows CI 결과 확인

Issue #82: https://github.com/alpaca0827/The-End-of-Wandering/issues/82


### 2026-12-15 — 공명자 CRUD 완료 후 선택 상태 보호

- [x] 전체 앱 로딩과 공명자 목록 전용 새로고침 분리
- [x] 공명자 추가/수정/비활성화 후 에코 보관함과 스캔 이력을 불필요하게 다시 조회하지 않도록 개선
- [x] 작업 중 선택이나 편집 입력이 바뀌었다면 완료 후 기존 UI 상태를 덮어쓰지 않도록 보호
- [x] 최신 공명자 목록 조회가 실제로 반영된 경우에만 완료 상태 메시지 표시
- [x] Windows CI 결과 확인

Issue #84: https://github.com/alpaca0827/The-End-of-Wandering/issues/84


### 2026-12-15 — 공명자 목록 요청과 선택 변경 버전 분리

- [x] 목록 새로고침 요청 버전과 사용자의 선택 변경 버전을 별도로 관리
- [x] 선택 변경이 발생해도 최신 공명자 목록 조회 결과는 반영
- [x] 조회 시작 이후 선택이 바뀌었다면 원래 요청의 선택 대상 대신 현재 사용자 선택 유지
- [x] Windows CI 결과 확인 — run 49528622973 성공

Issue #86: https://github.com/alpaca0827/The-End-of-Wandering/issues/86

## OCR 스캔 취소 경계 보강

- 게임 창 캡처 전에 취소 토큰을 확인해 이미 취소된 작업은 캡처를 시작하지 않습니다.
- 이미지 OCR 호출 전과 OCR 완료 직후에도 취소를 확인해, 취소를 즉시 관찰하지 못하는 OCR 공급자가 반환하더라도 결과 파싱을 진행하지 않습니다.
- Tesseract 엔진 잠금 대기 중 취소된 작업은 잠금을 획득한 뒤 실제 인식에 진입하지 않습니다.
- 통합 테스트에 캡처 전 취소, OCR 전 취소, OCR 공급자 실행 중 취소 시나리오를 추가했습니다.
- Issue #88: https://github.com/alpaca0827/The-End-of-Wandering/issues/88


### 2026-12-16 — OCR 캡처 입력 및 검토 단위 보강

- [x] 캡처 이미지 데이터가 null/빈 배열이거나 프레임 너비·높이가 유효하지 않으면 OCR 전에 실패 처리 — [PR #91](https://github.com/alpaca0827/The-End-of-Wandering/pull/91), Windows CI run 49737964919 성공
- [x] 잘못된 캡처 프레임에서 OCR 공급자가 호출되지 않는 통합 테스트 추가
- [x] OCR 필드 수정 시 원문·숫자 값·단위를 함께 저장하도록 Repository 계약 및 SQLite 갱신 보완 — [PR #93](https://github.com/alpaca0827/The-End-of-Wandering/pull/93), Windows CI run 49738683677 성공
- [x] 수정 값에 % 단위를 추가하거나 제거하는 회귀 테스트 확인
- [ ] 단위 수정 시 단위 의존 스탯 키(EntityKey)도 함께 재계산 — [PR #94](https://github.com/alpaca0827/The-End-of-Wandering/pull/95), Windows CI 확인 대기
- [x] 공격력 고정값↔백분율 양방향 수정 및 미확인 라벨 키 제거 통합 테스트

### 2026-12-16 — 게임 화면 캡처 GDI 리소스 정리

- [x] 화면 DC, 메모리 DC, 비트맵 핸들의 생성 실패를 각각 확인
- [x] BitBlt 실패를 포함한 모든 종료 경로에서 선택된 GDI 객체를 복원한 뒤 핸들 해제
- [x] Windows CI run 49739660665에서 WPF/WinForms 빌드 및 테스트 성공
- [ ] 실제 게임 창 캡처와 반복 캡처 후 리소스 안정성 확인 — [Issue #96](https://github.com/alpaca0827/The-End-of-Wandering/issues/96)


### 2026-12-16 — 사용자 지정 에코 스탯 가중치 및 보관함 점수 정렬

- [x] 사용자 지정 스탯 가중치로 개별 스탯 기여도와 총점 계산
- [x] 가중치 누락, 숫자 미확인, 사용되지 않은 가중치 구분
- [x] 에코 주옵션과 부옵션을 합산해 보관함 에코를 점수순으로 정렬하는 Domain 규칙 추가
- [x] Application의 에코 보관함 점수 순위 조회 유스케이스 추가
- [x] 중복 키, NaN/Infinity, 점수 오버플로 및 동점 정렬 경계 테스트
- [x] Windows CI 통과 — run 49742148810

PR #99: https://github.com/alpaca0827/The-End-of-Wandering/pull/99

점수 공식이나 기본 가중치는 임의로 고정하지 않는다. 실제 사용자 인터페이스에서 가중치를 입력하고 결과를 확인하는 작업은 별도 단계로 진행하며, 그 단계에서는 Windows 앱 실행 검증이 필요하다.


### 2026-12-16 — 에코 보관함 사용자 지정 점수 정렬 UI

- [x] 에코 보관함에 사용자 지정 `STAT_KEY=WEIGHT` 입력 영역 추가
- [x] 줄바꿈/세미콜론 구분, 소수/음수 가중치 파싱 및 잘못된 값/중복 키 검증
- [x] 사용자 가중치 적용 후 점수순 정렬 연결
- [x] 기존 검색/코스트/세트 필터와 점수 정렬 결합
- [x] 가중치 미적용/숫자 미확인 스탯 개수 안내
- [x] 겹치는 비동기 점수 계산의 오래된 응답 방지
- [x] Windows CI 통과 — run 49742942941
- [ ] Windows 앱에서 가중치 입력, 점수순 정렬, 검색/필터 조합 로컬 검증

PR #101: https://github.com/alpaca0827/The-End-of-Wandering/pull/101

### 2026-12-16 — 에코 보관함 점수 정렬 최신 상태 유지

- [x] 가중 점수순 상태에서 보관함이 다시 로드되면 현재 보관함 데이터 기준으로 점수를 재계산
- [x] 보관함 새로고침 시작 시 진행 중인 이전 점수 계산 응답 무효화
- [x] 사용자가 다른 정렬 방식으로 전환하면 진행 중인 점수 계산 응답 무효화
- [x] 점수 계산 실패 시 오래된 점수를 비우고 최근 저장순으로 안전하게 복귀
- [x] Windows CI 결과 확인 — run 49748779558 성공
- [ ] WPF 로컬에서 에코 추가·수정·가져오기 후 점수순 정렬 갱신 확인

Issue #104: https://github.com/alpaca0827/The-End-of-Wandering/issues/104
PR #105: https://github.com/alpaca0827/The-End-of-Wandering/pull/105


### 2026-12-16 — 에코 보관함 일괄 추가 입력 경계 검증

- [x] Application 유스케이스에서 null 항목과 최대 5,000개 제한 검증
- [x] SQLite Repository에서도 동일한 최대 배치 크기 제한 적용
- [x] 일괄 추가 시작 전 취소 토큰 확인
- [x] null 항목, 초과 배치, 취소된 요청의 저장 전 거부 통합 테스트 추가
- [ ] Windows CI 결과 확인

Issue #106: https://github.com/alpaca0827/The-End-of-Wandering/issues/106


### 2026-12-16 — 출시 공명자 기본 카탈로그

- [x] 3.8 기준 출시 공명자 58명(5성 46명, 4성 12명) 등록
- [x] 방랑자 속성 변형을 단일 공명자로 관리
- [x] 신규 DB 및 기존 DB 업그레이드에서 기본 목록 자동 삽입
- [x] 기존 수동 등록/이관 데이터 보존 및 재초기화 중복 방지
- [x] 공명자 목록에 별 등급과 한국어 속성 표시
- [ ] Windows CI 결과 확인

Issue #108: https://github.com/alpaca0827/The-End-of-Wandering/issues/108


### 2026-12-16 — 파티 프리셋 저장 기반 1차 구현

- [x] 파티 프리셋과 3개 멤버 슬롯 Domain 모델 추가
- [x] 이름/슬롯 범위/중복 공명자/빌드 참조 조건을 Application 경계에서 검증
- [x] SQLite 스키마 v10에 파티 프리셋 및 슬롯 테이블 추가
- [x] 신규 DB와 기존 v9 DB가 순차 마이그레이션을 통해 v10으로 올라가도록 구성
- [x] 프리셋 CRUD 및 슬롯 1~3 순서, 빈 슬롯 저장/조회 구현
- [x] 선택한 빌드가 같은 공명자에 속하는지 트랜잭션 내에서 확인
- [x] 잘못된 빌드 참조로 수정이 실패해도 기존 프리셋을 보존하도록 구성
- [x] DB 백업 복원에서 스키마 v10 및 파티 테이블 검증 지원
- [ ] Windows CI 결과 확인
- [ ] 다음 단계: WPF 파티 편집 화면과 사이드바 연결
- [ ] 파티 구성 이미지 내보내기 및 시뮬레이션은 후속 단계

Issue #114: https://github.com/alpaca0827/The-End-of-Wandering/issues/114


### 2026-12-16 — 파티 프리셋 WPF 편집 화면

- [x] 사이드바의 준비 중 항목을 실제 파티 프리셋 진입 버튼으로 교체
- [x] 파티 목록과 신규 프리셋 작성 화면 추가
- [x] 1~3번 슬롯별 공명자 선택 기능 추가
- [x] 선택한 공명자의 빌드 이력에서 연결할 빌드를 선택하는 기능 추가
- [x] 프리셋 생성·수정·삭제 및 재조회 연결
- [ ] 최신 Windows CI 통과 확인
- [ ] Windows 데스크톱에서 실제 화면 및 CRUD 수동 테스트



### 2026-12-16 — 파티 구성 PNG 내보내기

- [x] 저장된 파티 프리셋을 1600×900 PNG 카드로 렌더링
- [x] 파티 이름과 설명, 1~3번 슬롯, 공명자 이름·속성·희귀도 표시
- [x] 슬롯별 연결 빌드 상태 표시
- [x] 빈 슬롯과 빌드 미연결 상태를 구분해 표시
- [x] 저장 대화상자를 통한 PNG 내보내기 연결
- [ ] 최신 CI 및 실제 Windows 이미지 저장 테스트

---

## 2026-12-17 — main 통합 및 Windows 배포 준비

- [x] 한국어 공명자 속성명과 속성 아이콘/색상 키를 연결해 아이콘 누락 수정 — PR #117 병합, Windows CI 성공
- [x] 파티 프리셋 저장소, WPF 편집 화면, 슬롯별 빌드 연결 및 PNG 내보내기를 main에 통합 — PR #118 병합, Windows CI 성공
- [x] Windows 빌드 워크플로가 main과 master 푸시를 모두 검증하도록 수정 — PR #119 병합
- [x] Windows x64 self-contained 게시 및 실행 파일/OCR tessdata 포함 검증 추가 — PR #120 병합
- [x] 파티 프리셋과 배포 패키지의 수동 Windows 테스트 체크리스트 추가
- [ ] 실제 버전 태그를 통한 ZIP 아티팩트 업로드와 GitHub Release 생성 확인
- [ ] 새 Windows 환경에서 압축 해제, 첫 실행, 데이터베이스 생성, 재실행 및 백업/복원 확인
- [ ] 파티 프리셋 CRUD 및 PNG 내보내기 실제 UI 확인
- [ ] 게임 화면을 이용한 OCR 캡처/인식 정확도 확인

현재 자동 검증은 Windows x64 게시 결과에 실행 파일과 OCR 학습 데이터가 포함되는 것까지 확인한다. 실제 게임 화면 캡처, 화면 배치, OCR 정확도 및 UI 조작은 Windows 로컬 수동 검증 항목으로 남긴다.



### 2026-12-17 — Windows 배포 패키지 검증 자동화 보강

- [x] ZIP 생성과 SHA-256 체크섬 생성을 공용 PowerShell 스크립트로 통합 — PR #123 병합
- [x] ZIP 내부 실행 파일, README 및 OCR traineddata 포함 여부 검증
- [x] 생성한 SHA-256 체크섬을 별도 재계산해 일치 여부 검증
- [x] 잘못된 버전 태그 입력 거부 테스트 추가
- [x] 실행 파일 누락, tessdata 폴더 누락, traineddata 파일 누락 입력 거부 테스트 추가 — PR #124 병합, Windows CI run 50029301528 성공
- [ ] 실제 버전 태그를 푸시해 GitHub Release에 ZIP과 체크섬 파일이 함께 첨부되는지 확인
- [ ] 새 Windows 환경에서 ZIP 압축 해제 및 첫 실행/데이터 생성 확인

자동화된 패키징 테스트는 Windows CI에서 통과했다. 실제 GitHub Release 생성은 버전 태그 푸시를 통해, 데스크톱 동작은 Windows 로컬 수동 테스트를 통해 별도로 확인해야 한다.


### 2026-12-17 — Release 태그 생성 안전성

- [x] GitHub Release 생성 명령에 `--verify-tag`를 추가해 이미 원격에 존재하는 태그만 Release에 첨부하도록 제한 — PR #129 병합, Windows CI 성공
- [x] 패키지 입력 검증에서 빈 실행 파일·README·OCR traineddata 거부 — PR #128 병합
- [ ] 실제 버전 태그 푸시로 ZIP/체크섬 Actions 아티팩트와 GitHub Release 첨부 검증
- [ ] 새 Windows 환경에서 압축 해제, 첫 실행, DB 생성 및 재실행 검증

실제 태그 푸시와 공개 Release 생성은 명시적인 배포 승인 후 수행한다. 자동 CI 성공은 실제 GitHub Release 생성이나 새 Windows 환경 실행을 대신하지 않는다.


### 2026-12-21 — 에코 조합 최적화 1차 구현

- [x] 사용자 지정 스탯 가중치 합계를 기준으로 보관함 에코 조합을 비교하는 Domain 최적화 규칙 추가 — PR #133
- [x] 에코 개수(1~5), 총 코스트 제한(0~20), 선택적 목표 세트 키 및 최소 세트 개수 제약 적용
- [x] 동일 에코 중복 선택 방지, 코스트 미확인 에코 제외 및 제외 개수 반환
- [x] Application 유스케이스에서 저장된 보관함을 읽어 최적화 결과 반환
- [x] DP 기반 조합 탐색 및 결정적 동점 처리 테스트 추가
- [x] Echo Library WPF 화면에 최적화 패널과 결과 목록 연결 — PR #134
- [x] 입력/보관함 변경 중 오래된 최적화 결과가 새 상태를 덮어쓰지 않도록 요청 버전 관리
- [x] 세트 효과와 캐릭터별 전투 공식은 계산하지 않는다는 UI 안내 추가
- [x] Windows CI 통과 — PR #133 run 50744372948, PR #134 run 50744678880
- [ ] Windows 데스크톱에서 에코 최적화 입력, 조합 결과, 빈 결과, 미확인 코스트 제외 안내 수동 검증

현재 결과는 사용자가 직접 지정한 스탯 가중치 점수에 대한 조합 추천이다. 실제 세트 효과, 공명자별 전투 공식, 게임 버전별 밸런스 계수는 반영하지 않으며, 관련 데이터와 계산식이 검증되기 전까지 추천 결과를 실제 전투 최적해로 표현하지 않는다.


### 2026-12-21 — 에코 추천 조합 빌드 적용

- [x] 추천 에코를 슬롯에 배치하는 Domain 규칙 추가: 코스트 내림차순, 같은 코스트는 보관함 ID 오름차순, 1~5개·유효 ID·확인된 코스트 검증
- [x] Application/Repository에 선택 빌드의 기존 에코 슬롯 전체를 추천 조합으로 교체하는 기능 추가
- [x] 기존 슬롯 제거와 추천 에코·주옵션·부옵션 삽입을 단일 SQLite 트랜잭션으로 처리해 실패 시 전체 롤백
- [x] 적용 시점에 보관함을 다시 조회해 삭제되거나 변경된 추천 에코가 있으면 다시 최적화하도록 안내하고 기존 슬롯 보존
- [x] Draft/NeedsReview 빌드만 적용 가능하도록 Application·Repository·확정 빌드 보호 트리거 유지
- [x] WPF 최적화 패널에 '선택 빌드에 추천 조합 적용' 버튼과 명시적 확인 대화상자 추가
- [x] 적용된 에코는 수동 출처·미검증 스냅샷으로 저장하고 보관함 항목과 다른 빌드에는 영향을 주지 않음
- [x] 통합 테스트에서 슬롯 순서/동점 처리, 기존 슬롯·스탯 교체, 확정 빌드 거부, 잘못된 입력 거부, 트랜잭션 롤백 검증
- [ ] Windows 데스크톱에서 확인 대화상자, 적용 후 슬롯 표시, 취소/실패 시 기존 슬롯 보존 수동 검증
