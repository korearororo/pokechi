# 7세대 카드 검수 결과

기준: korearororo/pokechi, commit `37986aa3a53aabbcd0c650ecc898086aa5dfe948` (`codex/gen7-linear-63-69`). 검수일 2026-10-16.

## 결론

- 확정 데이터 결함 1건: 실버디 비노말 17폼이 전부 `type1=normal`로 등록되어 폼명과 도감 타입 배지가 불일치한다. 희귀 펫 액자의 타입 인레이도 노말 색을 사용한다. 불꽃·물 폼 일반/이로치 실제 브라우저 캡처는 `silvally-types-browser.png`.
- 157폼 × 일반/이로치 = 314색상 카드쌍(펫 정보 + 도감)을 **실제 dot 클라우드 브라우저에서 모두 직접 시각 확인**했다. 전체 캡처 수집도 동일한 314쌍, 14페이지다. 단순 소스 검사나 자동 캡처 수집만을 시각 확인으로 세지 않았다.
- 314쌍에서 종명·폼명 가로 넘침 0, 이미지 로드 실패 0. 75개 폼명은 종명과 두 줄로 분리되고 이로치 별은 별도 영역에 표시된다. 긴 `텅구리 (알로라의 모습 · 주인 포켓몬)`도 근사 화면에서 잘림·겹침 없이 표시된다.
- 11개 주인폼은 펫 58×58px(일반 50×50px), 도감 70px(일반 64px) 영역으로 확대된다. 원본 GIF 캔버스가 같다는 이유로 주인 크기 누락으로 판정하지 않는다. `totem-sizing-browser.png` 참조.
- 희귀 37폼/74색상 모두 팔레트가 연결되고 브라우저 근사 정보창에서 액자를 확인했다. 네크로즈마 황혼/새벽은 폼별 팔레트가 다르다. Ultra Beast는 현재 고정 메타데이터의 normal 분류를 그대로 사용한다.
- Sun/Moon 배경은 검수표의 SHA-256과 일치한다: `7a3918fd14b25448a9583e9e530e18afa6fa91d53a1bb685f77d9e8b54e5fe22` (1,992,719 bytes).

## 확정 결함: 실버디 타입

근거:

1. `assets/pokemon-gen7-data.csv` 92행은 노말 폼, 93–109행의 나머지 17폼도 타입 필드가 전부 normal이다.
2. `PokemonCatalog.cs` 245행은 CSV의 type1/type2를 그대로 `species.Types`로 로드한다.
3. `Pokechi.cs` 2471–2472행은 이 types로 도감 배지를 그린다. 944–949행의 희귀 액자 인레이 역시 `species.Types`를 사용한다.
4. `silvally-types-browser.png`에서 `타입:파이어`, `타입:워터` 폼명이 보이지만 배지가 ‘노말’인 것을 직접 확인했다.

고정 커밋 근거 링크:

- https://github.com/korearororo/pokechi/blob/37986aa3a53aabbcd0c650ecc898086aa5dfe948/assets/pokemon-gen7-data.csv#L92-L109
- https://github.com/korearororo/pokechi/blob/37986aa3a53aabbcd0c650ecc898086aa5dfe948/PokemonCatalog.cs#L229-L250
- https://github.com/korearororo/pokechi/blob/37986aa3a53aabbcd0c650ecc898086aa5dfe948/Pokechi.cs#L2421-L2474

수정하지 않았다. 타입/인레이 검수는 이 결함이 해결되기 전 통과로 처리하면 안 된다.

## 검수 환경과 실제 앱 실행 한계

- dot 클라우드 Linux Debian 13. Chromium 브라우저 뷰포트 1188×761, devicePixelRatio 1. 생성된 갤러리는 CSS 1배 260×142 펫 창, 260×109 도감 카드다.
- 기존 승인된 Linux 브라우저 검수기(원래 commit `8ef714d61b781cc184f6b9df2c9fe97ea26d9283`)를 격리 복사하고 현재 고정 커밋의 두 줄 이름·희귀 팔레트·Gen7 배경·주인 크기 규칙을 반영했다. 앱 저장소 소스와 GIF는 바꾸지 않았다.
- 314색상 레코드는 `browser-card-metrics.json`; 모든 페이지는 `cards-001-024.png`부터 `cards-313-314.png`까지다. 각 페이지를 직접 보고 이름/폼/타입 영역과 펫/도감 레이아웃을 확인했다. 자료는 일반/이로치 대기 GIF의 여러 임의 시점 정지 캡처이며 애니메이션 전 프레임 검증 자료는 아니다.
- Linux에는 Windows .NET Framework `csc.exe`, dotnet, Mono, Wine이 없다. `build.ps1`은 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`와 System.Windows.Forms를 요구하고 앱은 user32/kernel32를 사용한다. 이 검수에서 실제 WinForms 실행·빌드·Windows DPI 검사·설치 검사는 수행하지 않았다.
- 대체 글꼴은 Noto Sans CJK KR 계열이며 Windows Malgun Gothic/GDI+의 글자 메트릭, 여백, 힌팅과 같다는 증거는 없다. 브라우저의 `ControlPaint` 계열 액자 명암/안티앨리어싱도 근사값이다.
- 입자 애니메이션, 네이티브 ImageAnimator 타이밍·미러링, Windows 창/스크롤/트레이, 실제 계정·성장·저장 상태는 이 카드 보고서의 통과 범위가 아니다. 실제 앱과 동등한 최종 UI 통과로 표현하지 않는다.
- 사용자 PC, 실제 사용자 state.txt, 확률·게임 규칙, Git 원격은 건드리지 않았다. 외부 공개나 업로드는 하지 않았다.

## 현재 파일

- `source/`: 고정 커밋 소스와 Gen7 CSV 사본. `adapter-manifest.json`에 SHA-256.
- `browser-review/`: 기존 검수기를 갱신한 격리 시각 검수 페이지.
- `source-findings.json`: 157폼/37희귀/11주인/75이름폼 구조와 실버디 17결함 대상.
- `browser-card-metrics.json`: 314색상 레코드, 글자 넘침·이미지 로드 결과, 실제 표시 크기.
- `silvally-types-browser.png`: 확정 타입 불일치 대표 화면.
- `totem-sizing-browser.png`: 일반/주인 레트라 확대 비교.
- `long-form-browser.png`: 가장 긴 폼명과 이로치 별 분리 예시.

실행 중인 검증된 로컬 주소: `http://127.0.0.1:8787/review-evidence/cards/browser-review/index.html`. 이 주소는 dot 클라우드 컴퓨터에서만 쓰는 검수 서버이며 외부 공유 링크가 아니다.
