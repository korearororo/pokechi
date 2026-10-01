# tornadus-therian 연구용 스프라이트 검수

- 정확한 모습의 일반/이로치 전투 애니메이션은 `authored/references/gen5-missing/sources.json`의 SHA-256과 URL로 고정했다.
- `tools/DraftMissingBattleSprites.py`로 50px 최근접 픽셀화, 정수 픽셀 보폭, 필요한 모습의 좌우 반전을 적용했다. 소스 원본과 초안은 보존했다. 이는 완전 수작업으로 새로 그린 자산이 아니다.
- 일반/이로치 대기·이동 16프레임을 채팅 안에서 확인하고 `tools/VerifyReviewedSprite.py`로 구조·해시를 검증했다. 이동은 전투 포즈 기반의 걷기/부유 근사이며 일부 모습은 정면을 향한다. 앱에서 실제 재생하고 방향감·품질을 최종 승인해야 한다.
- `native-review/acceptance.json`은 연구용 준비 목록에만 적용된다. 원본 이미지의 재배포 권리는 확인되지 않았고 `productionReady=false`이며 설치 패키지에는 넣지 않는다.

## 2026-10-01 날개 펼침 크기 보정

- 이전 초안은 열린 날개의 전체 너비에 맞춰 이동 상태만 축소되어 몸통 크기가 급변했다. `tools/DraftMissingBattleSprites.py`에서 대기·이동 모두 원본의 1/2배 고정 비율과 같은 몸통 기준점을 사용한다. 날개 끝은 48px 안쪽 화면에 맞게 잘라 몸통 크기를 유지한다.
- 이전 승인본은 `native-review-v1/`에 보존했다. 새 일반/이로치 대기·이동 전체 프레임을 채팅에서 확인했고 구조·해시 검사를 통과했다. 연구용 시안이며 실제 앱 재생·재배포 권리 확인 전이다.
