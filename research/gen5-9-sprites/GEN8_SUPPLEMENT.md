# 8세대·히스이 원본 기반 보완 · HAN-274

## 현재 상태

**208모습/1,248GIF의 검수용 변환과 Windows 디코딩 검사를 마쳤다.** 앱 자산 승격이나 미술 합격은 아니다. 월드캡 피카츄는 사용자 결정에 따라 별도 도트 원본과 일반·이로치 팔레트를 사용하며, 이동 중에도 정지 포즈를 유지한다.

| 선택한 원본 경로 | 조합 |
| --- | ---: |
| 기존 고정 PMD 원본 | 957 |
| 갱신된 정확한 PMD 원본 | 3 |
| 공개된 indexed follower 원본/일반·이로치 팔레트 | 102 |
| 사용자 선택 indexed 정지 도트·원본 팔레트 | 6 |
| 보이는 모습 공유 근거가 있는 진짜 데인차/포트데스 | 12 |
| 같은 사탕공예의 공통 이로치 마휘핑 원본 | 168 |
| 합계 | 1,248 |

현재 모든 `visualReview=pending`, `productionReady=false`, `appIntegrated=false`다. 기존 사용자 저장과 설치본·앱 코드·앱 graphics는 변경하지 않았다.

## 출처와 변환 방식

### 갱신 원본

기존 조사 후 SpriteCollab의 `209eb143d6f354f40c32f592440d5ba92b2cc36d`를 고정해293부족/보류 조합을 다시 대조했다. 꼬치조 이로치3방향은 정확한 새 원본으로 확보했다. 원래 조사표/파일은 유지하고,새28파일은 `forms-updated/gen8`에 보존했다. 나머지 미등록과 기존 보류는 새 커밋에서도 해결된 것으로 집계하지 않았다.

`gen8-updated-tracker-source.json`, `gen8-updated-source-manifest.json`, `gen8-updated-source-audit.csv`가 새 커밋/URL/해시와 비교를 기록한다.

### 부족 폼의 공개 follower 도트

[pokeemerald-expansion 고정 원본](https://github.com/rh-hideout/pokeemerald-expansion/tree/7b4344c7ee867c98c8fb9d6026791df4f8eaecf7/graphics/pokemon)을 사용했다. 원본 indexed PNG와 원본 normal/shiny PAL을 인덱스로 연결하며RGB색 대응을 추정하지 않는다. 히스이 포푸니 암컷은 별도 `overworldf.png`를 사용했다. 원본의 측면 자세와 고유 좌우 그림을 유지한다. 원본에 좌측만 있는6칸 시트는 원본 좌측을 우측으로 반전하고,8칸 시트는 양쪽 고유 타일을 각각 사용한다.

17모습/양색34변형의102방향 결과를 선택했다. 한 색만 원본이 부족한 경우 양색 모두 같은 indexed 몸체를 사용해 서로 다른 그림체를 섞지 않았다. 보행은 원본의 두 자세를4회 순서로 배치한400ms 검수 주기이며,이를 원작 엔진의 정확한 보행 속도라고 주장하지 않는다. 새 다리 자세나 정지 그림의 흔들림을 합성하지 않았다.

다른 조사 후보인 데인차/포트데스/데스판 follower도 보존했지만,그 중 정적 자세인16이동 후보는 그대로 표시했다. 최종 검수용 선택에는 기존 PMD의 실제 부유 프레임과 진품 공유 근거를 적용했다. 후보 전체138GIF를 모두 최종 선택으로 집계하지 않는다.

### 마휘핑 이로치 공유

상류 소스의 `ALCREMIE_REGULAR_SPECIES_INFO(sweet, cream, color)`는 `frontPic`과`shinyPalette`를 사탕공예별로 공유하고 크림별 구분을 두지 않는다. 이를 공통 이로치 몸체의 **근거에 따른 추론**으로 명시하고,같은 장식의 기존 PMD 밀키바닐라 이로치 애니메이션을56개 크림 식별자에 연결했다. 새로 일반색을 재채색하지 않았다. 크림63식별자·장식·일반색과 수집 분리는 유지한다. 정확한 외형 대조와 앱 내 표시 검수는 후속 단계다.

### 진짜/가짜 데인차·포트데스

상류 소스의 PHONY와ANTIQUE 두 엔트리는 같은 정면 및 follower 그림을 명시 참조한다. 이 표준 방향에서 보이지 않는 바닥 인증 표식을 새로 그리지 않고,보이는 PMD 원본은 공유하되 식별자·수집·진화는 별도로 유지하는 검수용 후보를 만들었다. 바닥 표식을 따로 그린 것으로 설명하지 않는다. 근거 배열과 한계는 `sharedFormEvidence`와 각 결과의`limitation`에 남긴다.

### 보류17조합 재확인

- 포트데스·데스판의8이동 조합은 크롭한 자세는1종이지만,전체 타일 픽셀은 각각4종/3종이고 원본 프레임의 위치가 달라 실제로 부유한다. 그 원본 이동을 그대로 유지했다. 새 흔들림을 만들지 않았다.
- 마휘핑 밀키민트의 네잎/꽃/스타 장식은 각 시트의(77,6)에알파3인 픽셀1개가 있다. GIF는 반투명 알파를 저장할 수 없어,복사한 프레임에서 이 거의 투명한3픽셀만 알파0으로 명시 변환했다. 원본 PNG는 변경하지 않았다. 나머지 가시 색/불투명 픽셀은 보존한다. 해당 변환을 무손실이라고 설명하지 않는다.

## 월드캡 피카츄: 사용자 선택 반영

2026-10-20 사용자가 **별도 도트 원본 사용 — 정지 포즈임을 기록**을 선택했다. 고정 pokeemerald-expansion의 `graphics/pokemon/pikachu/world/front.png`에 해당 원본 `normal.pal`과 `shiny.pal`을 각각 적용했다. 대기·우측·좌측 모두 원본 정면 한 포즈와 1,000ms 주기를 사용한다. 모자 반전·새 보행·흔들림을 만들지 않는다. 일반·이로치는 색과 수집 식별자를 분리한다.

기존 PokéAPI의 동일 색상 34프레임/1,020ms 애니메이션은 선택 전 비교 원본으로 보존했다. `world-cap-reference-conflict.png` 및 기존 contact sheet의 월드캡 행은 선택 전 자료다. 현재 결과는 `world-cap-selected-static.png`에 표시한다. 이 비교는 전체 재생·앱 검수의 증거가 아니다.

## 결과물·재현·검증

- `gen8-source-resolution.csv`:1,248결과와 원본 선택 방식/공유/명시 알파 수정/한계.
- `gen8-prepared-manifest.json`:208모습의6GIF,원본·변환 해시,레이아웃/시간·프레임과 검증 결과.
- `prepared/gen8/`: 모든 검수용GIF. 그림체·정확한색상·실제재생·카드/선택 검수는 아직이다.
- `supplement-gen8-20261020/`: 실제 공개 소스,원본 PAL,credits/README/참조 코드와 변환 후보. 개인정보·계정 저장은 없다.

```powershell
python -X utf8 -B tools/CollectGen8UpdatedSources.py
python -X utf8 -B tools/SupplementGen8Gaps.py
python -X utf8 -B tools/PrepareGen8Sprites.py
powershell -NoProfile -ExecutionPolicy Bypass -File tests/gen8-prepared.ps1
```

실제 통과:208범위 식별자/1,248파일/원본·결과 해시/시간·캔버스/3명시 알파픽셀 검사와 별도WindowsGDI+ 디코딩. **5,856프레임**이Pillow의프레임수·지연·크기와 같고 빈 프레임·테두리 잘림·반투명 알파가 없었다. 앱 창/입력 훅/계정 연결/Windows설정은 사용하지 않았다. 실제 시간 기반 재생과 사용자 입력/카드 검수를 대신하지 않는다.
