# 마샤도 평상시 머리색 추가 검토 — 2026-10-16

범위는 일반·이로치 × 정면·오른쪽·왼쪽 6조합이다. `7977084`에서 검수 통과한 공통 체형·그림체·동작을 유지하고 머리 픽셀의 RGB만 교정했다. 대기는 7프레임/700ms, 이동은 4프레임/600ms이며 캔버스·프레임별 알파·불투명 경계·재생 시간은 이전과 같다. 왼쪽 이동은 기존 앱 정책대로 오른쪽 원본을 미러링한다.

## 근거와 판단

- [공식 썬·문 설명](https://www.pokemon.co.jp/ex/sun_moon/pokemon/maboroshi_02/)은 기술을 쓸 때 등 전력으로 상대에게 맞설 때 몸 일부가 녹색으로 변한다고 설명한다. 같은 페이지의 [평상시 일러스트](https://www.pokemon.co.jp/ex/sun_moon/common/images/pokemon/maboroshi_02/portrait.png)는 회색 머리이고 [전력 상태 일러스트](https://www.pokemon.co.jp/ex/sun_moon/common/images/pokemon/maboroshi_02/evolution2.png)는 녹청색과 노란 불꽃을 보인다.
- 공식 페이지에는 이로치 평상시 설명이 없다. 보완 근거인 [썬·문 이로치 게임 모델 캡처](https://archives.bulbagarden.net/wiki/File:Spr_7s_802_s.png)는 회색 계열의 중립 자세를 보여 준다. 이는 공식 호스팅 자료가 아니라 Bulbagarden에 보관된 게임 모델 이미지다. 원본 게시 날짜는 2017-03-15이며, 이미지 자체를 참고자료로 사용했다. 중립 자세와 전력 상태의 불꽃 표현 부재를 평상시 대조 근거로 판단했다.
- 추가로 고정된 PokeAPI 저장소의 별도 `other/home/` [일반 모델 렌더](https://raw.githubusercontent.com/PokeAPI/sprites/ba403973fdf9d0ac59175813861e6a1f8ed5020c/sprites/pokemon/other/home/802.png)와 [이로치 모델 렌더](https://raw.githubusercontent.com/PokeAPI/sprites/ba403973fdf9d0ac59175813861e6a1f8ed5020c/sprites/pokemon/other/home/shiny/802.png)를 함께 확인했다. 둘 다 회색 계열의 평상시 자세로, 기본 커뮤니티 도트와 다른 자료다. 렌더의 조명·미세 RGB 차이를 도트 팔레트로 직접 변환하지 않고 기존 PMD 원본 팔레트를 사용했다.
- 이전에 머리색을 가져온 PokeAPI 기본 `pokemon/802.png`·`pokemon/shiny/802.png`는 상태별 게임 원본을 보증하지 않는다. [고정 버전 PokeAPI 저장소 설명](https://github.com/PokeAPI/sprites/blob/ba403973fdf9d0ac59175813861e6a1f8ed5020c/README.md)은 기본 도트가 Gen5 스타일 모음이며 650번 이후에 커뮤니티 도트를 포함한다고 명시한다. 따라서 이 두 참고 PNG의 초록/보라색을 평상시 팔레트의 단독 근거로 쓰지 않는다.

일반색 머리는 고정된 기존 PMD 일반색 원본의 회색을 복원했다. 이로치 머리는 고정된 기존 PMD 이로치 원본의 회색 팔레트 `(97,97,97)`, `(77,79,80)`, `(44,46,47)`만 공통 형상에 적용했다. 새 색이나 도트를 만들지 않았다. 일반·이로치의 미세한 머리 명암 차이는 남기고 현재 몸·눈 팔레트는 유지했다. 정확한 RGB의 공식 일치 판정이 아니라, 평상시 상태와 선택 원본 팔레트가 함께 뒷받침하는 교정이다.

## 보존과 검증

- `before/`에는 `7977084`의 GIF 4개, 전체 검수표, 수정 자산 매니페스트, 비교 이미지/매니페스트를 원본 해시와 함께 보존했다. 최초 dot 원본 검수표·증거는 기존 `../gen7-dot-review-original/`에 그대로 있다.
- 현재 검수표는 마샤도 6행에 이전 해시 `preCalmSha256`와 이번 비교 경로를 추가했다. 최초 dot 해시·판정·증거를 보존했다. 다른 936행의 기존 필드는 동일하다. 일반색 3행은 평상시 원본 복원으로 최초 dot의 GIF 해시와 다시 같아졌다.
- `references/`에는 이번에 확인한 공식 평상시/전력 일러스트와 게임 이로치 캡처를 원본 바이트로 보관한다. 출처 URL·SHA-256, GIF별 전후 해시·프레임·머리 변경 픽셀 수는 `evidence.json`에 있다.
- `before-after.png`는 일반·이로치의 정면·좌우 첫/중간 프레임을 같은 배율로 비교한다. `tools/VerifyMarshadowCalmReview.py`가 머리 이외 픽셀, 알파·크기·프레임·시간의 동일성과 이전 증거 해시를 확인한다.

dot의 새 팔레트 재확인과 Windows 네이티브 화면·동작 검수는 남아 있다. HAN-68은 진행 중으로 유지한다.

검증 결과: `tests/gen7-headless.ps1`, `build.ps1 -LocalOnly`, `VerifyGen7Integration.py --built-root dist` 통과. 설치기/ZIP은 재생성하지 않았다. 앱 창을 열거나 사용자 저장을 변경하지 않았다.
