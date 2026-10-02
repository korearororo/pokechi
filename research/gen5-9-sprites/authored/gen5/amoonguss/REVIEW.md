# amoonguss 연구용 스프라이트 검수

- 정확한 모습의 일반/이로치 전투 애니메이션은 `authored/references/gen5-missing/sources.json`의 SHA-256과 URL로 고정했다.
- `tools/DraftMissingBattleSprites.py`로 50px 최근접 픽셀화, 정수 픽셀 보폭, 필요한 모습의 좌우 반전을 적용했다. 소스 원본과 초안은 보존했다. 이는 완전 수작업으로 새로 그린 자산이 아니다.
- 일반/이로치 대기·이동 16프레임을 채팅 안에서 확인하고 `tools/VerifyReviewedSprite.py`로 구조·해시를 검증했다. 이동은 전투 포즈 기반의 걷기/부유 근사이며 일부 모습은 정면을 향한다. 앱에서 실제 재생하고 방향감·품질을 최종 승인해야 한다.
- `native-review/acceptance.json`은 연구용 준비 목록에만 적용된다. 원본 이미지의 재배포 권리는 확인되지 않았고 `productionReady=false`이며 설치 패키지에는 넣지 않는다.

## 2026-10-01 이동 방향 보정

- `tools/DrawGen5SideWalks.py`로 버섯 갓·몸통·버섯 팔·앞뒤 발을 50px 픽셀 도형으로 직접 그려 오른쪽 측면 4자세를 만들었다. 정면 대기는 기존 전투 참조 기반 그대로다. 기존 승인본은 `native-review-v1/`, 측면 시안은 `native-draft-side/`에 보존했다.
- 일반/이로치 네 상태 전체 프레임을 채팅에서 비교하고 구조·해시 검사를 통과했다. 걷기 그림체는 기존 PMD 원본보다 단순하므로 실제 앱 크기에서 최종 미술 승인이 필요하다. `productionReady=false`다.


## 2026-10-01 사용자 수정: 정면 이동 허용

- 사용자는 좌우를 바라보는 자세가 필수가 아니며 인터넷 원본 추출·도트화를 허용했다. 생성한 둥근 갓/큰 눈의 walk-sheet-20261001.png는 기존 정면과 어울리지 않는다는 사용자 피드백으로 기각했다. native-draft-shaded-walk는 앱에 적용하지 않았다.
- PMDCollab 최신 tracker의 0591에도 스프라이트 애니메이션 등록이 없음을 확인했다. Pokémon Database의 세대별 스프라이트, Spriters Resource의 BW 프레임 시트 검색 결과와 기존 Pokémon Showdown 원본을 비교했다. 별도 측면 보행 원본은 이번 검색에서 확보하지 못했다.
- 선택한 방식: 기존 대기와 동일한 BW 원본에서 일반/이로치 각 48프레임의 정면 몸통·팔 동작을 추출했다. 발을 새로 그리거나 단일 그림을 평행 이동하지 않았다. 이는 전용 측면 보행이 아닌 정면 원본 모션을 이동 중 재생하는 방식이다.
- tools/RepairAmoongussFrontMotion.py는 기존 대기의 축소 비율·좌표·팔레트와 원본 시간을 유지한다. 기존 대기의 4개 자세가 변환본에 픽셀 단위로 동일하게 존재함을 검사했다. 대기 GIF 두 개는 바이트 단위로 유지했다.
- 일반/이로치 48프레임 전수 시트 확인, 구조·루프·여백·해시 검사 통과. 기존 걷기는 native-review-before-front-motion에 보관하고 걷기 두 GIF만 native-review/prepared/assets에 교체했다. 실제 앱 재생 검수는 아직이며 화면/설정 조작은 하지 않았다.
- 출처: https://play.pokemonshowdown.com/sprites/gen5ani/amoonguss.gif 및 https://play.pokemonshowdown.com/sprites/gen5ani-shiny/amoonguss.gif. 원본 URL·해시는 authored/references/gen5-missing/sources.json에 보존한다.

- 2026-10-01 후속: Gen5PetReview18페이지의 실제 PetWindow에서 수정 후 일반/이로치 대기·이동 화면을 확인했다. 기존 비율·팔레트·명암 유지. 전체 루프 및 도감 직접 선택 검수는 별도 진행한다.

- 2026-10-02 사용자 피드백: 이동 중 뽀록나만 진행 방향과 보이는 좌우 방향이 반대였다. 48프레임 원본과 일반/이로치 GIF의 해시는 보존하고, 앱의 뽀록나 보행 표시에서만 일반 포켓몬과 반대 반전 기준을 적용한다. 방향 매핑 자동 검사는 추가했으며 최종 실제 화면 판정은 사용자 검수 대기다.
