# 개인용 7세대 빌드 기준 · 2026-10-16

이 문서는 비공개 작업 브랜치 `codex/gen7-linear-63-69`의 앱 소스 커밋 `9988423`으로 만든 7세대 로컬 빌드를 기록한다. 앱 파일은 Git에 포함되지 않는다. 공개 배포 승인이나 전체 그래픽 검수 완료를 뜻하지 않는다.

## 로컬 빌드

- 명령: `powershell -ExecutionPolicy Bypass -File .\build.ps1 -LocalOnly`
- `dist/Pokechi.exe`: 254,976바이트, SHA-256 `45F3A1EBDCDA6195B73FB6CE158378A6706D6A5B3A20E712BD2472EE72015C0B`
- 앱 자산: 7세대 157모습/782GIF, 전체 1006모습/전국도감 809종. `python -X utf8 -B tools/VerifyGen7Integration.py --built-root dist`에서 생성된 `dist/assets`의 데이터 CSV·Sun/Moon 테마·782GIF가 원본 해시와 일치했다.
- `-LocalOnly`는 ZIP·설치기를 만들지 않는다. 기존 설치 앱이나 바탕화면 바로가기를 갱신하지 않았고 `dist/Pokechi.exe`도 실행하지 않았다. 재현할 다른 Windows PC에서는 이 브랜치를 받은 뒤 같은 명령을 실행한다.

## 비화면 패키지 빌드 · 2026-10-16

- 같은 소스에서 `powershell -ExecutionPolicy Bypass -File .\build.ps1`을 실행해 ZIP과 설치기를 새로 만들었다. 실행·설치는 하지 않았다. 이전 2026-10-08 산출물은 덮어쓰기 전에 `diagnostics/previous-package-20261008/`에 각각 복사해 보존했다.
- 새 `dist/Pokechi.exe`: 254,976바이트, SHA-256 `E4E86380DBAD6E8B700718C116752BF2615CBBD89B2988868A143B24261B265D`.
- 새 `Pokechi-Windows.zip`: 45,509,320바이트, SHA-256 `A324132BD3EC073DD0F09123C4F84422E38CA18DDC755049528D4962D845EAFE`.
- 새 `Pokechi-Setup.exe`: 45,594,624바이트, SHA-256 `FEA0158124C1C83BCCB9E4083350846A15128FD8CA1AC2E52085A258B9DEEF2B`.
- ZIP의 7세대 GIF 782개, 카탈로그 CSV 2개, Sun/Moon 테마와 실행 파일 등 786개 지정 파일의 해시가 `dist` 원본과 일치한다. ZIP 전체 CRC 검사에서 손상 항목이 없었다. 설치기를 **실행하지 않고** 어셈블리 리소스 `PokechiPayload.zip`을 읽어 해시를 비교했으며, 위 ZIP 해시와 동일했다. `VerifyGen7Integration.py --built-root dist`도 재통과했다.
- 재검증 명령: `powershell -ExecutionPolicy Bypass -File .\tests\gen7-package.ps1`. 이 스크립트는 ZIP의 모든 파일 4,317개를 `dist` 및 저장소의 현재 `assets/`·README·라이선스·공개 클라우드 설정과 목록·내용 해시로 대조한다. 오래된 빌드 자산이 남거나 빠진 파일, 중복·위험한 ZIP 경로, 7세대 GIF 782개, 설치기 내장 ZIP 동일성도 검사했다. 결과 `PASS`(원본 자산 4,313개와 빌드 자산 4,313개가 정확히 일치). 별도로 `tests/gen7-headless.ps1`도 재통과했다. 둘 다 앱/설치기의 진입점을 실행하지 않는다.
- `powershell -ExecutionPolicy Bypass -File .\tests\installer-paths.ps1`도 통과했다. 사용자 지정 경로, 기존 앱 폴더 갱신, 패키지 범위 제거, ZIP 경로 탈출 거부, 격리 폴더 안에서 바로가기 생성·갱신 8회와 오류 진단을 확인했다. 실제 설치나 사용자 바로가기는 변경하지 않았다.
- 7세대 진화 경로 117개에서 실제 간선 63개를 추출해 `gen7-scope.csv`의 모든 진화 전·후 연결과 정확히 대조한다. 각 폼의 알 출발/진화 단계도 선택 정책과 비교한다. `tests/VerifyGen7EvolutionPaths.py`는 링크 두 개를 맞바꿔 간선 개수가 유지되는 오류와 알 출발 단계 오류를 각각 주입해 검출을 확인했다. `tests/gen7-headless.ps1`에 포함되어 재통과했다.
- 7세대 희귀 37모습은 각 액자와 일반/이로치 등장 파티클을 화면 밖 비트맵에 실제로 그려 비어 있지 않은 픽셀, 예외 없음, 효과 수명을 확인했다. 일반 120모습은 희귀 액자가 선택되지 않음을 확인했다. 이는 출력 경로의 구조 검사이며 화면에서의 색감·위치·움직임 승인과 구분한다.
- 7세대 포함 전체 도감의 빈 수집 상태에서 알 25,000회 표본은 일반색 일반/희귀, 이로치 일반/희귀 순으로 `22,533 / 1,229 / 1,124 / 114`였고, 최초 알의 이로치 판정 20,000회 중 `984`회였다. `PokemonCatalog`의 가중치 `900/50/45/5` 및 최초 이로치 `1/20`을 유지하며, 표본 검사는 큰 확률 회귀를 잡는 통계 검사이지 정확한 확률의 증명이나 실제 사용자 뽑기 기록은 아니다.
- `powershell -ExecutionPolicy Bypass -File .\tests\cloud-headless.ps1` 통과. 7세대 알로라 폼 일반/이로치 계정 스냅샷·복원, 최종 진화체 XP=0 규칙, 나몰빼미의 색상별 성장 XP, 5세대 전용 모드 차단, 암호화 로컬 저장·백업·계정 격리와 가짜 두 기기 충돌 병합을 확인했다. 테스트는 메모리 가짜 서버와 `diagnostics/` 격리 저장만 사용했다. 실제 계정·라이브 서버·화면을 통한 동기화는 미검증이다. 창을 여는 `tests/cloud.ps1` 전체는 실행하지 않았다.
- 설치 후 경로·바로가기·실제 화면·사용자 저장·계정 연동 검사는 여전히 수행하지 않았다. 이 패키지의 존재는 외형 전수검수 또는 공개 재배포 승인 근거가 아니다.

## 실행한 검사와 실행하지 않은 검사

- 통과: `powershell -ExecutionPolicy Bypass -File .\tests\gen7-headless.ps1`(원본·앱 자산 942검수행, 782GIF, 314회 7세대 일반/이로치별 독립 뽑기 및 선택/격리 저장 복원, 1~4세대 레거시 카탈로그, 구형 저장 읽기/백업, 5세대 전용 필터·별도 저장 경로, 전체 1006개 한국어 이름/226개 폼명 폭). dot 검수표에 기입된 판정은 재검증해도 보존하고, 원본 해시가 바뀌면 덮어쓰지 않고 실패하는 별도 회귀도 통과했다.
- 통과: 기존 `tests/Gen6CatalogTests.cs` 창 없는 회귀. 6세대 119모습, 진화, 좌우 자산, 희귀 색상·테마가 유지된다.
- 컴파일만 확인: `CatalogTests`, `AutoRerollTests`, `Gen5PreviewTests`, `Gen6CatalogTests`, `NameLayoutTests`, `SpriteDirectionTests`, `SpriteAnimationTests`, `Gen5ModeTests` 8개 테스트 진입점. 화면이나 WinForms 컨트롤을 여는 테스트 본문은 실행하지 않았다.
- 미실행: 앱/도감 창의 직접 클릭·스크롤·GIF 실제 동작·주인 크기·DPI, 7세대 942행 전체 외형/폼/색상/좌우 시각 판정, `tests/run.ps1`의 창이 뜨는 UI 테스트, 자동 리롤의 실제 창 동작, 실제 계정/다른 PC 동기화, 설치기 실행·실제 설치, 외부 재배포 권리 판정. ZIP·설치기 파일 구조와 내장 ZIP 해시만 위와 같이 창 없이 확인했다. 이 항목은 통과한 구조 검사로 대체하지 않는다. HAN-68의 실제 시각 전수 검수는 dot의 클라우드 PC에서 진행한다.
- 이번 빌드에서 이전부터 있던 `CloudWindow.cs`의 CS4014 비동기 호출 경고와 `Pokechi.cs`의 CS0414 필드 경고가 표시됐다. 컴파일 실패는 없었고, 두 경고의 동작 적합성을 새로 판정하지는 않았다.

## 저장 보존과 구버전 복귀

- 실제 사용자 `%APPDATA%\Pokechi\state.txt`와 계정 데이터는 열거나 변경하지 않았다. 테스트는 새 임시 폴더의 파일과 생성된 `dist` 아래 모드 표식만 사용하고 표식을 복구했다.
- 7세대 수집 키가 저장된 뒤 6세대 이하 구버전 앱으로 돌아가면 그 앱의 카탈로그가 새 키를 모른다. 구버전 실행/저장 전 앱을 종료하고 `state.txt` 및 관련 동기화 상태를 별도로 백업한다. 구버전에서 저장하면 새 키·진행이 누락될 수 있으므로 7세대 전용 백업을 보존한다. 기존 설치본을 자동으로 덮어쓰지 않았다.

dot 인계 범위는 `research/gen5-9-sprites/gen7-app-review-matrix.csv`의 942행이다. 각 행의 `visualReview`는 `pending-dot-cloud-pc`로 남아 있다.
