# 8세대·히스이 개인용 빌드 (HAN-278)

제품/패키지 기준 커밋 **61a62bf1f9b5415b1c176d58351fd8e547fe4ebd**, 브랜치 `codex/gen8-hisui-linear-272-278`. 전체1214모습/905종,이번추가208모습/135종(신규96종),8세대GIF1248개다. 자산과이전세대보존/검수는GEN8_INTEGRATION.md·GEN8_UI.md·GEN8_AUDIT_20261020.md를따른다.

| 결과물 | 크기(bytes) | SHA-256 |
|---|---:|---|
| dist/Pokechi.exe | 270848 | e0990b50afde3686c03f52d0c90e4ca1937798070481bd24d56bcf83816abd73 |
| Pokechi-Windows.zip | 47200351 | 3cf7a1829093fd76e314f7893f893a41c47e8d64720634e322d02a92a1a9515f |
| Pokechi-Setup.exe | 47285760 | ccc04ad867564d798e792ab7a7cb63d857b453e6714b5628f9cf3ef0323dd934 |


바이너리는Git제외다. 작업루트의 `Pokechi-Setup.exe`, `Pokechi-Windows.zip`과 `dist/Pokechi.exe`를사용한다. 이번작업에서GitHub릴리스게시나실제사용자설치본업데이트는수행하지않았다.

## 빌드·검사

- build.ps1: 전체Cloud소스를포함한Windows실행파일/ZIP/설치기빌드성공. 기존공개용서버설정검증통과.
- tests/gen8-package.ps1:5576파일의소스↔dist↔ZIP바이트일치,Gen8GIF1248개,설치기의embedded payload↔ZIP해시일치. 기존7세대789GIF도패키지에유지된다.
- tests/gen8-package-smoke.ps1:격리된한글사용자/설치폴더에페이로드압축해제후실제빌드EXE를로드했다. 별도프로세스3회에서1214카탈로그·이전이상해풀저장/XP73·흥나숭이로치/XP123/자동리롤을저장·복원했다. 엔트리포인트·키보드훅·네트워크·설치기등록은호출하지않았다.
- tests/installer-paths.ps1:설치경로검증/업데이트폴더/범위한정삭제/경로탈출거부와한글·공백사용자바로가기생성/교체8회/실패진단통과. 실제시작메뉴·바탕화면은바꾸지않았다.
- tests/run.ps1:이전도감/희귀·색상뽑기·저장호환,자동리롤31검사,5세대도감/필터/저장,6세대119모습,전체1214이름/350폼명,176모습1942걷기프레임반전과대표애니메이션회귀통과. 총범위숫자와세대버튼기대값만8세대에맞춰갱신했고기존세대별기대값은보존했다.
- tests/gen7-headless.ps1:기존157모습/314색상선택·저장/37희귀연출/63진화간선·5세대전용모드·메테노/마샤도보정/검수표보존통과. 표본25000회22480/1287/1122/111,최초이로치20000회976.
- tests/gen8-integration.ps1:7696검사. tests/gen8-ui.ps1:1753검사. 전체프레임과실제재생은선행277에서완료.
- tests/keyboard-recovery.ps1:51검사, tests/shutdown-cancellation.ps1:180검사통과. 최신Git기준에없던이미배포된키보드복구/종료취소수정461fe7e·412f275를보존했다.
- tests/cloud.ps1:모의HTTP/로그인·PKCE콜백·CAS충돌/취소·오프라인합치기·DPAPI/계정별로컬선물/로그아웃·두클라이언트·실제PetWindow계정연결점/색상별XP/업로드전입력보존·백오프·계정전환회귀통과. 실제Google/Supabase서버에는접속하지않았다.

실제APPDATA/Pokechi의현재진행·암호화계정/수령기록9파일을검사전후SHA-256으로대조해불변을확인했다. 해시스냅샷은diagnostics에만있으며내용/인증자료를Git에넣지않았다.

## 재현

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/gen8-package.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/gen8-package-smoke.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/run.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/gen7-headless.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/gen8-integration.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/cloud.ps1
```

바이트동일재빌드를보장하지않는다. 매빌드마다최종해시를새로기록한다. `gen8-personal-build-20261020.json`은기준소스파일해시/실행결과/바이너리해시를포함한다.

## 남은 예외

현재사용자설치위치의일반설치기실행·바로가기/레지스트리등록·실제앱업데이트는미수행이다. 실제서버로그인/PC간동기화·장시간인간사용도이번검사에포함하지않는다.125/150%DPI는사용자중단상태로유지한다. 모든PC가신규종을알수있도록같은최신판을사용해야한다. 기존로컬계정별선물기록및다른PC중복수령한계는변경하지않았다.

이번요청범위인8세대·히스이단계272~278은정리했으며9세대279에는착수하지않았다.
