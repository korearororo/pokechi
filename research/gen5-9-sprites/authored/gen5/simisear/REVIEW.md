# simisear 연구용 스프라이트 검수

- 정확한 모습의 일반/이로치 전투 애니메이션은 `authored/references/gen5-missing/sources.json`의 SHA-256과 URL로 고정했다.
- `tools/DraftMissingBattleSprites.py`로 50px 최근접 픽셀화, 정수 픽셀 보폭, 필요한 모습의 좌우 반전을 적용했다. 소스 원본과 초안은 보존했다. 이는 완전 수작업으로 새로 그린 자산이 아니다.
- 일반/이로치 대기·이동 16프레임을 채팅 안에서 확인하고 `tools/VerifyReviewedSprite.py`로 구조·해시를 검증했다. 이동은 전투 포즈 기반의 걷기/부유 근사이며 일부 모습은 정면을 향한다. 앱에서 실제 재생하고 방향감·품질을 최종 승인해야 한다.
- `native-review/acceptance.json`은 연구용 준비 목록에만 적용된다. 원본 이미지의 재배포 권리는 확인되지 않았고 `productionReady=false`이며 설치 패키지에는 넣지 않는다.

## 2026-10-01 이동 방향 보정

- `tools/DrawGen5SideWalks.py`가 보존된 야나키 PMD 오른쪽 걷기4자세를 팔레트·귀·불꽃 머리·꼬리 끝의 픽셀 단위 보정으로 바오키 측면 보행 시안에 맞췄다. 정면 대기는 이전 전투 참조 기반 그대로다. 야나키 PMD 원본의 제작자·비상업적 이용 조건을 승계하므로 재배포 검토가 필요하다.
- 기존 승인본은 `native-review-v1/`, 중간 시안은 `native-draft-side/`, 새 연구용 승인본은 `native-review/`에 남겼다. 50px에서 일반/이로치 대기·오른쪽 이동 전체 프레임을 채팅에서 확인하고 구조·해시 검사를 통과했다. 앱 배포 승인은 아니다.


## 2026-10-01 실제 화면 검수 후 수정

실제 PetWindow에서 대기 대비 측면 이동의 몸집·명암 차이를 발견했다. 사용자 승인 뽀록나 참고 방식을 적용하여 같은 BW 원본 일반/이로치 48프레임의 정면 동작으로 걷기 두 GIF를 교체했다. 기존 대기 파일은 변경하지 않았고 대기 네 자세의 픽셀 일치 검사를 통과했다.

- 원본: authored/references/gen5-missing/simisear/{normal,shiny}.gif. 원본 해시 및 변환 정보는 native-draft-front-motion/manifest.json.
- 재현: `python tools/RepairAmoongussFrontMotion.py simisear`. 생성은 초안 폴더에만 수행한다.
- 이전 적용본: native-review-before-front-motion 보존. 일반/이로치 48프레임 시트 전체를 확인했다.
- 실제 Gen5PetReview 4/30에서 수정 전후 일반/이로치 대기·이동을 관찰했다. 대기와 이동 사이 비율·명암 차이가 해소됐다. 도감 직접 선택·전체 루프 실제 프레임 검수는 별도 미완료다.
- VerifyPreparedSprites 통과. tests/run.ps1 통과: 176모습/1942 보행 프레임 좌우 렌더링 포함. 에이전트의 로컬 수정이며 사용자 개별 승인이나 외부 재배포 승인으로 기록하지 않는다.
