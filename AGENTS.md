# Pokechi 작업 가이드

## 2026-10-20 9세대 최신 사용자 범위

코라이돈·미라이돈은 기본형태를 각각 1개만 사용한다. 제한/리미티드·주행·유영·활공 8형태 제외. 최종139모습/123종(신규120종),834조합,제외60이며 아래147모습/882조합은 결정 전 이력이다. HAN-279/284 범위·조사 완료 후 HAN-285 원본 보완을 진행한다. 미해결7형태는 별도 제작 대신 이 최신 사용자 결정으로 제외됐다.


## 2026-10-20 9세대 순차 작업 착수

브랜치 `codex/gen9-linear-279-289`, 기준 `6f55237c`. Linear 순서: HAN-279 범위 → HAN-284 자산 조사 → HAN-285 보완 → HAN-286 기능 → HAN-287 UI → HAN-288 검수 → HAN-289 빌드. 8세대 완료7건은 사용자 요청으로 복구 가능한 삭제를 했으며 완료 근거는 HAN-290에 보존했다.

HAN-279: 후보199개를 대조해 포함147모습/123종(신규906~1025의120종), 제외52개, 진화53간선, 후속882조합을 기록했다. 필드 이동 형태는 포함하고 전투 중 일시 변신은 제외한다. 붉은 달 다투곰은 독립 개체, 모으령 양폼은 타부자고로 연결한다. 범위/메타데이터 검사 통과. 자산·외형 검수·앱 연결은 아직 완료가 아니다. `research/gen5-9-sprites/GEN9_SCOPE.md` 참조. 기존 사용자 저장·1~8세대 자산·Windows DPI 불변.


이 문서는 이 저장소에서 작업하는 AI 코딩 에이전트를 위한 지침이다. 사용자와의 대화는 한국어로 진행한다. 변경 전에 관련 코드를 읽고, 기존 사용자 데이터와 무관한 작업물은 보존한다.

후속 작업의 우선순위와 완료 기준은 `ROADMAP.md`에 있다. 다음 기능을 구현할 때 먼저 해당 단계를 확인하고 순서대로 진행한다.

## 2026-10-20 8세대·히스이 최신 상태

가라르179·히스이29의208모습/135종(신규96종)을추가해전체1214모습/905종이다. 1248GIF와원본·PAL·출처/변환도구를보관했다. 월드캡은사용자선택에따른양색정지도트이며좌우이동에도같은포즈를사용한다. 기존1~7세대그래픽은보존했다.

155진화경로/133범위간선·8세대필터·지역별테마·한국어폼명·일반/이로치수집/XP·동기화형식을연결했다. 7696기능검사·1753UI검사·전체5856프레임검증과1248조합실제시간재생(동적1202/정적46/멈춤0),416카드선택/저장·대표실제스크롤/이로치호출검수통과. 키보드복구51·종료취소180과기존세대/자동리롤/계정모의회귀도통과했다.

개인용EXE/ZIP/설치기빌드및5576패키지파일·설치기페이로드해시검사,한글경로에서실제빌드의3프로세스저장복원통과. 사용자기록9파일해시불변. 실제사용자설치본업데이트/릴리스게시·실제서버동기화는수행하지않았다.125/150%DPI중단유지. 상세 `docs/GEN8_PERSONAL_BUILD_20261020.md`와관련3문서를따른다.

9세대HAN-279는다음별도단계로남겨두었다. 아래과거체크포인트는당시상태이며현재완료기록이우선한다.

## 현재 제품 범위

- Pokechi Desktop 3.0.0 소스는 Windows용 독립 WinForms 앱이다. VS Code 확장이나 Electron 프로젝트가 아니다. 기존 설치본은 별도로 확인한다.
- 7세대 완료 당시 1006모습/809종 검수 기록: 7세대 157모습/789GIF와 출처 기록은 `assets/pokemon/gen7/`에 있다. 현재 자동 회귀와 실제 창942조합 시간 기반 재생(움직임910/정적대기32/멈춤0),314카드 렌더 및 대표 직접 스크롤·이로치 선택 검수는 통과했다. 알로라 이로치6조합의 색상 근거 보류는 유지하며125/150% DPI는 사용자 요청으로 중단했다. 상세 docs/GEN7_AUDIT_20261017.md와 ROADMAP.md의 최신 기록이 과거 체크포인트보다 우선한다. 설치본은 별도로 확인한다. 8세대는 현재 앱에 연결했고,9세대는 연구 자료다.
- 전역 키보드 훅은 타이핑 키의 횟수만 센다. 문자 내용·키 이름·입력 대상 앱을 기록하거나 전송하는 기능을 추가하지 않는다.
- 이로치 3마리 첫 계정 연동 선물은 현재 로그인 계정 ID별로 이 PC의 암호화된 로컬 기록에서 관리한다. 서버 보상 SQL 002는 적용하지 않았고 같은 계정의 다른 PC 중복 수령은 막지 못한다. 상세는 ROADMAP.md 최신 항목을 따른다.
- 포켓몬 선택은 일반색·이로치를 별도 수집 대상으로 보며, 선택된 색상에서 미진화체/단일 진화 포켓몬 → 1차 진화체 → 최종 진화체 순서다. 이로치를 먼저 발견하면 일반색도 함께 발견 처리한다. 새 알은 상호 배타적인 일반색 일반 90%, 일반색 희귀 5%, 이로치 일반 4.5%, 이로치 희귀 0.5% 가중치로 뽑고, 후보가 없는 칸은 제외해 남은 가중치로 재분배한다. 최초 스타팅 알은 일반 포켓몬 중 이로치 5%다. 변경 요청이 없다면 이 규칙을 유지한다.

## 주요 파일

- `Pokechi.cs`: 앱 진입점, 저장 상태, 키보드 훅, 펫 창, 도감 창, 파티클과 UI.
- `PokemonCatalog.cs`: 종·진화 데이터 로딩, 스프라이트 경로, 뽑기와 이로치 확률.
- `assets/pokemon-data.js`, `assets/pokemon-evolutions.js`, `assets/pokemon-names-ko.csv`: 현재 도감 데이터. 데이터 형식은 `PokemonCatalog`의 파서에 의존한다.
- `assets/pokemon/`: 앱에서 사용하는 1~8세대 일반/이로치 대기·걷기 GIF. 5~8세대 카탈로그는 각 `assets/pokemon-gen*-data.csv`, `assets/pokemon-gen*-paths.csv`를 읽는다. `assets/generation-themes/`는 카드 테마 이미지.
- `Installer.cs`: 사용자별 Windows 설치/제거 프로그램.
- `build.ps1`, `run.ps1`: 빌드·실행 진입점. `run.ps1`은 `dist/Pokechi.exe`가 이미 있으면 다시 빌드하지 않는다.
- `tests/CatalogTests.cs`: 도감, 확률, 저장 호환성, 도감 UI 등의 회귀 테스트.
- `research/gen5-9-sprites/`: 후속 세대 자산 조사·원본·보완본. 현황은 `SUMMARY.md`, `AVAILABILITY.md`, `completed-17/README.md`를 읽는다.
- `tools/PromoteGen6Assets.py`, `tools/CorrectGen6PumpkabooHighlight.py`, `tools/VerifyGen6Integration.py`: 6세대 자산 재현·한정 팔레트 보정·창 없는 등록/해시 검사. 검수 자료와 952행 검수표는 `temp/gen6-app-review-20261012/`에 있다.
- 7세대 범위·원본·보완·앱 연결 재현은 `tools/PlanGen7Scope.py`, `AuditGen7Assets.py`, `SupplementGen7Gaps.py`, `PrepareGen7Sprites.py`, `PromoteGen7Assets.py`, `VerifyGen7Integration.py`를 본다. `tests/gen7-headless.ps1`은 앱 창을 열지 않는다. dot 전달용 검수표는 `research/gen5-9-sprites/gen7-app-review-matrix.csv`다.

## 다른 Windows PC에서 이어서 작업하기

1. 현재 7세대 작업을 이어가려면 `git clone --branch codex/gen7-linear-63-69 https://github.com/korearororo/pokechi.git`으로 저장소와 작업 브랜치를 받는다. 기존 클론에서는 미커밋 작업을 먼저 확인한 뒤 `git fetch origin` 후 해당 작업 브랜치를 체크아웃한다. 6세대 전용 기준 브랜치는 `codex/gen6-windows-final-review`다.
2. PowerShell에서 저장소 폴더로 이동해 `powershell -ExecutionPolicy Bypass -File .\build.ps1`을 실행한다. `build.ps1`은 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`를 사용하므로 이 컴파일러가 있는 Windows 환경이 필요하다. 현재 빌드에는 Node.js 또는 .NET SDK가 필요 없다.
3. 앱을 실행하려면 `run.cmd`를 열거나 `powershell -ExecutionPolicy Bypass -File .\run.ps1`을 실행한다. 코드·자산 변경 후에는 `run.ps1`만 호출하지 말고 먼저 `build.ps1`을 다시 실행한다.
4. 빌드 결과는 `dist/Pokechi.exe`, `Pokechi-Windows.zip`, `Pokechi-Setup.exe`다. 이 파일들은 Git에 포함되지 않으며 새 PC에서 다시 생성한다.

회귀 테스트(저장소 루트에서 PowerShell):

```powershell
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /main:PokechiDesktop.Tests /out:tests\CatalogTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs tests\CatalogTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
& .\tests\CatalogTests.exe
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
```

WinForms UI 테스트가 포함되어 있으므로 Windows 데스크톱 세션에서 실행한다. 화면 배치·애니메이션 변경은 자동 테스트 외에 실제 앱에서 확인한다.
사용자의 명시적 허용 없이 포켓치 앱 창·WinForms UI 테스트를 띄우거나 컴퓨터의 마우스·키보드를 조작하지 않는다. 창 없는 검증과 로컬 빌드는 진행 가능하며, 7세대는 `powershell -ExecutionPolicy Bypass -File .\tests\gen7-headless.ps1`를 사용한다.

## 상태, 배포 및 안전

- 사용자 성장 기록은 저장소 밖의 `%APPDATA%\Pokechi\state.txt`에 있다. 클론하거나 빌드해도 기존 PC의 플레이 상태가 새 PC로 자동 복사되지 않는다. 상태 이전이 필요하면 앱을 종료한 뒤 이 파일을 별도로 백업·이동한다. 테스트를 위해 실제 사용자 상태 파일을 덮어쓰지 않는다.
- `.gitignore`는 `dist/`, `diagnostics/`, `*.exe`, `*.zip`을 제외한다. 설치 파일을 배포하려면 빌드한 파일을 별도 전달하거나 GitHub Release에 첨부한다.
- `assets/`에는 현재 실행에 필요한 파일이 있다. 빌드·설치 패키지에서 이를 누락하지 않는다. 스프라이트 이름/경로를 바꾸면 카탈로그 로딩과 테스트도 함께 확인한다.
- 외부 포켓몬 이미지·타입 아이콘의 재배포 권리는 별도로 확인해야 한다. 특히 `assets/type-icons/SOURCE.txt`와 `research/gen5-9-sprites/licenses/`의 출처·조건을 검토하고, 조사 자산을 곧바로 배포 패키지에 넣지 않는다.
- 저장 형식을 수정할 때 기존 `state.txt`와 레거시 저장 파일을 읽을 수 있게 유지하고, 필요하면 백업·마이그레이션 테스트를 추가한다. 일반/이로치 성장 XP는 선택적 `colorProgress` 줄로 분리하며 기존 `progress` 줄도 계속 읽는다.
- 변경 후 관련 테스트와 빌드를 실행하고, 수행하지 못한 검증은 결과에 명시한다. 사용자 요청 없이 기존 진행 데이터 삭제, 대량 자산 교체, 릴리스 게시 또는 확률/게임 규칙 변경을 하지 않는다.

## 2026-10-16 7세대 작업 체크포인트

- Linear HAN-63~65의 범위·원본 조사·부족 자산 보완은 완료했다. 157모습/942색상·동작·방향 조합, 인터넷 원본으로 채운 부족 105조합, 35변형 비교 시트와 출처 해시는 `research/gen5-9-sprites/GEN7_SCOPE.md`, `GEN7_ASSET_AUDIT.md`, `GEN7_SUPPLEMENT.md`에 있다.
- HAN-66/67의 도감·진화·일반/이로치 저장·Sun/Moon 카드 배경·기존 희귀 액자/파티클 규칙은 코드·자산 연결 및 창 없는 검사 완료, 실제 UI 미검수로 In Review다. Ultra Beast는 고정된 종 메타데이터의 비전설/비환상 판정을 유지하여 뽑기 희귀 그룹을 임의로 바꾸지 않는다. 7세대 전체 실제 화면 검수(HAN-68)는 dot의 클라우드 PC에 남긴다. 비공개 개인용 빌드와 해시·창 없는 회귀(HAN-69)는 `docs/PERSONAL_GEN7_BASELINE.md`에 기록했다.
- 현재 소스는 `%APPDATA%\Pokechi\state.txt`를 덮어쓰지 않고 격리 테스트 파일로 저장 복원을 확인한다. 7세대 직접 실행·설치·Windows DPI 검사와 외부 재배포 권리 판정은 아직 하지 않았다. 아래 2026-10-12 체크포인트는 당시의 6세대 기록이다.

## 2026-10-12 최신 체크포인트

- 현재 작업 브랜치는 `codex/gen6-windows-final-review`다. 6세대 650~721번 72종/119모습을 앱에 연결했다. 펌킨인은 보통 크기만 등록하며, 이브이→님피아 진화 경로를 포함한다. XY 카드 배경과 716~721번 전설·환상 액자/파티클 분류를 연결했다.
- 모든 공용 펫 정보창·도감 카드에서 명시적 이름/폼 표기를 두 줄로 표시하고 이로치 별은 분리한다. 사용자 승인된 후파 기본폼 표시 영역만 원본 28프레임의 불투명 경계로 확대하며 다른 폼과 원본 GIF는 보존한다. `tests/run.ps1`, `tests/gen6-windows.ps1`, `tests/gen5-mode.ps1`, `tests/cloud.ps1 -TestRoot <짧은 격리 자산 사본>`, 자산 감사 및 로컬 빌드가 통과했다. 상세 현재 결과와 남은 실화면 QA는 WORK_SUMMARY.md 최상단을 우선한다.
- 작은 호바귀 이로치 대기·걷기의 털 하이라이트만 원본 팔레트 인덱스에 근거해 갈색에서 회색으로 보정했다. 원본은 `research/gen5-9-sprites/prepared/gen6/`에 유지된다. `assets/pokemon/gen6/provenance.json`에 원본과 결과 해시를 구분한다.
- 952행 검수표의 idle-left 238행은 실제 앱처럼 정면 고정 출력이다. 구조·해시 검사는 통과했지만 실제 화면에서 전 모습 일반/이로치·걷기·카드 배치 검수는 계속 남아 있다. 외부 자산 권리도 미확인이다. 기존 5세대 전용 저장 모드 및 사용자 저장은 보존한다.
- 당시의 `6세대 보류`, `1~5세대만 연결` 기록은 아래 날짜의 이력이다. 최신 범위 판단에는 이 체크포인트와 ROADMAP.md 최상단을 우선한다.

## 2026-09-29 진행 상태

- 로컬 위치 D:\Projects\pokechi, 브랜치 codex/roadmap-ui-first. ROADMAP.md의 최신 순서를 따른다: 아이콘 → 자동 리롤 → 5~9세대 자산 → 앱 연결. 전설·환상 전용 연출 제외.
- 3.0.0 소스에는 조작 버튼·자동 리롤·5세대 연결·1~5세대 전설/환상 액자와 파티클·첫 실행 변경 안내가 구현돼 있다. tests/run.ps1로 기존 회귀, 자동 리롤 및 5세대 카탈로그 검사를 실행한다. 새 저장 필드 autoReroll/autoRerollPending는 구버전 기본 OFF이고, 안내문 선택은 state.txt와 별도 파일에 기록한다.
- 실제 격리 UI 검증 완료 범위와 남은 배율 검증은 ROADMAP.md 기록 참조. tools/PetUiPreview.cs는 별도 diagnostics 저장과 키보드 훅 없는 검증 창이다.
- 추가 모습은 사용자 확정으로 지속되는 성별·지역·계절 등 포함, 전투 일시 변신 제외. research/gen5-9-sprites/FORM_SCOPE.md 우선. 5세대176모습은 로컬 앱 자산으로 반영됐지만 전체 미술 검수·외부 배포 권리 승인은 남아 있다.

## 최신 사용자 목표와 검수 방식

5세대 도감·실제 호출·일반/이로치·대기/이동 전수 검사와 수정 후 빌드·배포·Git 업로드를 진행한다. 6세대 작업은 보류한다. 뽀록나처럼 기존 정면과 같은 원본의 애니메이션을 추출·변환하는 방식을 우선 참고한다. 좌우 측면 자세는 필수가 아니다. 비율·색·표정·명암을 기존 그림과 맞추고, 출처·프레임·해시를 보존한다. Windows 화면 배율 설정과 실제 사용자 저장은 변경하지 않는다. ROADMAP.md의 사용자 승인 참고 방식을 따른다.

## 2026-10-01 게임 중 화면 조작 금지

사용자가 게임 중이므로 명시적으로 화면 작업 재개를 허용하기 전까지 창 실행, UI 자동화, 마우스·키보드 조작, 화면 설정 변경, 창이 뜨는 테스트를 하지 않는다. 자동 목표 재개는 화면 조작 허용이 아니다. 화면에 영향을 주지 않는 파일 검토·기록 작업만 진행한다.

## 2026-10-01 화면 검수 재개 허용
사용자가 화면 조작을 다시 허용했다. 위 게임 중 금지 조건은 해제하고 포켓치 검수에 필요한 창과 입력 작업을 재개한다. Windows 설정과 실제 사용자 저장은 계속 보존한다.

## 2026-10-02 사용자 요청 체크포인트
추가 검수보다 현재 진행 기록과 Git 업로드를 먼저 진행한다. ROADMAP.md와 WORK_SUMMARY.md 최상단 체크포인트 우선. 정적176/176·실제 비교176/176·직접 도감12/176, 다음 요테리. 최종 전수 검수·배포 완료로 설명하지 않는다.
