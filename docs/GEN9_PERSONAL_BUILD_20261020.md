# 9세대 개인용 빌드 (HAN-289)

2026-10-20. 제품 기준 커밋 `006022f8`, 브랜치 `codex/gen9-linear-279-289`. 코드·앱 자산·README의 개별 해시는 `research/gen5-9-sprites/gen9-personal-build-20261020.json`에 기록했다. 마지막 문서/검사 커밋은 이 결과를 정리하며 제품 코드를 바꾸지 않는다.

앱 전체 **1,353모습 / 전국도감 1,025종**. 이번 추가는 9세대 139모습 / 123종(신규120종)과 GIF 834개다. 코라이돈과 미라이돈은 기본형태만 각각 한 가지 사용한다. 자산 원본·팔레트·크레딧과 변환 도구를 함께 보관한다.

| 결과물 | 크기(bytes) | SHA256 |
|---|---:|---|
| dist/Pokechi.exe | 274432 | 480a419763760ac21f74752e736cf4f293068005d03f6a8b56a426263db086b9 |
| Pokechi-Windows.zip | 48273917 | eee208c8a8257a5bee6425270493c5c9c6027d7231ad67f466727d43373d3e4e |
| Pokechi-Setup.exe | 48359424 | 1731c37b0519aea51703c3f88391c1fa231d8aa2c5eef74c7c92d5bb8cf8c673 |

바이너리는 Git 제외이며 작업 루트의 설치기/ZIP과 dist의 실행 파일을 사용한다. 설치 파일 실행이나 현재 PC의 실제 설치본 업데이트, GitHub 릴리스 게시는 수행하지 않았다.

## 빌드·검사 결과

- `build.ps1`: 공개 서버 설정 검증 후 전체 Cloud 소스를 포함한 EXE·ZIP·설치기 생성 성공.
- `tests/gen9-package.ps1`: 소스↔dist↔ZIP의 **6,414파일** 바이트 일치, Gen9 GIF 834개, 설치기의 내장 ZIP 해시 일치.
- `tests/gen9-package-smoke.ps1`: 격리된 한글 사용자/설치 경로에 ZIP을 풀고 실제 빌드 EXE를 로드했다. 별도 프로세스 3회에서 전체 카탈로그, 이전 이상해풀 XP73, 나오하 이로치 XP123·자동 리롤의 저장·재시작 복원을 통과했다. 엔트리포인트·훅·네트워크·레지스트리는 호출하지 않았다.
- `tests/run.ps1`: 기존 도감·희귀/이로치 뽑기·이전 저장, 자동 리롤31, 5세대 전용 모드·도감/필터·6세대 연결, 전체1353 이름/382폼명, 176모습/1942걷기 프레임 반전과 대표 애니메이션 회귀 통과. 기존 검사에서는 전체 종수·필터 기대값만 새 범위로 갱신했다.
- `tests/gen5-mode.ps1`: 5세대 전용 스타팅·176모습 뽑기 소진·도감·별도 저장·모드 해제 후 원래 기록 복원을 통과했다. 추가 검사 첫 시도는 기존 검사에 남아 있던 7세대 총수1006 기대값에서 실패했다. 총수만1353으로 갱신한 뒤 재실행해 통과했고 5세대176 기대값과 격리 기준은 유지했다.
- `tests/gen7-headless.ps1`: 기존157모습·314색상 선택/저장·37희귀 연출, 63진화 간선, 메테노/마샤도 교정과 검수표 보존 통과. 무작위 표본 결과를 고정 확률의 증명으로 확대하지 않는다.
- `tests/gen8-integration.ps1`:7974검사, `tests/gen8-ui.ps1`:1753검사 통과. 앞선8세대 자산과 원본은 변경하지 않았다.
- `tests/gen9-integration.ps1`:6462검사. 139식별자·278색상 저장/동기화 형식·53간선·834경로, 5세대 격리·수집 소진·기존 저장 회귀 통과.
- `tests/cloud.ps1`: 모의 HTTP 로그인·PKCE·충돌 병합·오프라인 복원·DPAPI·계정별 선물·로그아웃·두 가상 클라이언트·실제 PetWindow 연결점 회귀 통과. 실제 Google/Supabase 서버는 검사하지 않았다.
- `tests/keyboard-recovery.ps1`:51검사, `tests/shutdown-cancellation.ps1`:180검사 통과. 자체 창 메시지/모의 입력으로 검사했으며 OS 종료나 강제 전원 차단은 하지 않았다.
- `tests/installer-paths.ps1`: 설치 경로 검증·업데이트 디렉터리·범위 제한 제거·경로 탈출 거부·한글/공백 바로가기 8회 생성/교체와 실패 진단 통과. 실제 바로가기와 설치 위치는 유지했다.
- 전체4330프레임·758동적/76정적대기·멈춤0, 1173UI 검사 및 실제 표시 창 검사는 `GEN9_AUDIT_20261020.md`, `GEN9_UI.md`에 별도 기록했다.

검사 전후 실제 사용자 저장·암호화 계정/수령 기록 9파일의 SHA256은 동일했다. 개인 경로와 내용은 diagnostics에만 보관하고 Git에 포함하지 않았다. 사용하지 않는 기존 필드 `startupNoticeHandled`의 CS0414 컴파일 경고는 남아 있으며 빌드 실패는 아니다.

## 재현

```powershell
pwsh -NoProfile -File build.ps1
pwsh -NoProfile -File tests/gen9-package.ps1
pwsh -NoProfile -File tests/gen9-package-smoke.ps1
pwsh -NoProfile -File tests/run.ps1
pwsh -NoProfile -File tests/gen7-headless.ps1
pwsh -NoProfile -File tests/gen8-integration.ps1
pwsh -NoProfile -File tests/gen9-integration.ps1
pwsh -NoProfile -File tests/cloud.ps1
```

매 빌드의 최종 해시는 새로 기록한다. 실제 설치본 업데이트·다른 물리 PC·실제 서버 동기화·장시간 사람 사용은 별도 검증이다. Windows125/150% 검사는 사용자의 중단 결정을 유지한다. 새 종을 모든 PC에서 인식하려면 각 PC에 같은 최신판이 필요하다. 계정별 선물의 기존 로컬 지급 범위와 확률은 변경하지 않았다.
