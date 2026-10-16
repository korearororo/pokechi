# 개인용 7세대 빌드 기준 · 2026-10-16

이 문서는 비공개 작업 브랜치 `codex/gen7-linear-63-69`의 앱 소스 커밋 `9988423`으로 만든 7세대 로컬 빌드를 기록한다. 앱 파일은 Git에 포함되지 않는다. 공개 배포 승인이나 전체 그래픽 검수 완료를 뜻하지 않는다.

## 로컬 빌드

- 명령: `powershell -ExecutionPolicy Bypass -File .\build.ps1 -LocalOnly`
- `dist/Pokechi.exe`: 254,976바이트, SHA-256 `45F3A1EBDCDA6195B73FB6CE158378A6706D6A5B3A20E712BD2472EE72015C0B`
- 앱 자산: 7세대 157모습/782GIF, 전체 1006모습/전국도감 809종. `python -X utf8 -B tools/VerifyGen7Integration.py --built-root dist`에서 생성된 `dist/assets`의 데이터 CSV·Sun/Moon 테마·782GIF가 원본 해시와 일치했다.
- `-LocalOnly`는 ZIP·설치기를 만들지 않는다. 기존 설치 앱이나 바탕화면 바로가기를 갱신하지 않았고 `dist/Pokechi.exe`도 실행하지 않았다. 재현할 다른 Windows PC에서는 이 브랜치를 받은 뒤 같은 명령을 실행한다.

## 실행한 검사와 실행하지 않은 검사

- 통과: `powershell -ExecutionPolicy Bypass -File .\tests\gen7-headless.ps1`(원본·앱 자산 942검수행, 782GIF, 314회 7세대 일반/이로치별 독립 뽑기 및 선택/격리 저장 복원, 1~4세대 레거시 카탈로그, 구형 저장 읽기/백업, 5세대 전용 필터·별도 저장 경로, 전체 1006개 한국어 이름/226개 폼명 폭). dot 검수표에 기입된 판정은 재검증해도 보존하고, 원본 해시가 바뀌면 덮어쓰지 않고 실패하는 별도 회귀도 통과했다.
- 통과: 기존 `tests/Gen6CatalogTests.cs` 창 없는 회귀. 6세대 119모습, 진화, 좌우 자산, 희귀 색상·테마가 유지된다.
- 컴파일만 확인: `CatalogTests`, `AutoRerollTests`, `Gen5PreviewTests`, `Gen6CatalogTests`, `NameLayoutTests`, `SpriteDirectionTests`, `SpriteAnimationTests`, `Gen5ModeTests` 8개 테스트 진입점. 화면이나 WinForms 컨트롤을 여는 테스트 본문은 실행하지 않았다.
- 미실행: 앱/도감 창의 직접 클릭·스크롤·GIF 실제 동작·주인 크기·DPI, 7세대 942행 전체 외형/폼/색상/좌우 시각 판정, `tests/run.ps1`의 창이 뜨는 UI 테스트, 자동 리롤의 실제 창 동작, 실제 계정/다른 PC 동기화, 설치기·ZIP, 외부 재배포 권리 판정. 이 항목은 위 통과 검사로 대체하지 않는다. HAN-68의 실제 시각 전수 검수는 dot의 클라우드 PC에서 진행한다.
- 이번 빌드에서 이전부터 있던 `CloudWindow.cs`의 CS4014 비동기 호출 경고와 `Pokechi.cs`의 CS0414 필드 경고가 표시됐다. 컴파일 실패는 없었고, 두 경고의 동작 적합성을 새로 판정하지는 않았다.

## 저장 보존과 구버전 복귀

- 실제 사용자 `%APPDATA%\Pokechi\state.txt`와 계정 데이터는 열거나 변경하지 않았다. 테스트는 새 임시 폴더의 파일과 생성된 `dist` 아래 모드 표식만 사용하고 표식을 복구했다.
- 7세대 수집 키가 저장된 뒤 6세대 이하 구버전 앱으로 돌아가면 그 앱의 카탈로그가 새 키를 모른다. 구버전 실행/저장 전 앱을 종료하고 `state.txt` 및 관련 동기화 상태를 별도로 백업한다. 구버전에서 저장하면 새 키·진행이 누락될 수 있으므로 7세대 전용 백업을 보존한다. 기존 설치본을 자동으로 덮어쓰지 않았다.

dot 인계 범위는 `research/gen5-9-sprites/gen7-app-review-matrix.csv`의 942행이다. 각 행의 `visualReview`는 `pending-dot-cloud-pc`로 남아 있다.
