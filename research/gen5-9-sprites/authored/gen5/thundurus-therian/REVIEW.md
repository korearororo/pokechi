# thundurus-therian 연구용 스프라이트 검수

- 정확한 모습의 일반/이로치 전투 애니메이션은 `authored/references/gen5-missing/sources.json`의 SHA-256과 URL로 고정했다.
- `tools/DraftMissingBattleSprites.py`로 50px 최근접 픽셀화, 정수 픽셀 보폭, 필요한 모습의 좌우 반전을 적용했다. 소스 원본과 초안은 보존했다. 이는 완전 수작업으로 새로 그린 자산이 아니다.
- 일반/이로치 대기·이동 16프레임을 채팅 안에서 확인하고 `tools/VerifyReviewedSprite.py`로 구조·해시를 검증했다. 이동은 전투 포즈 기반의 걷기/부유 근사이며 일부 모습은 정면을 향한다. 앱에서 실제 재생하고 방향감·품질을 최종 승인해야 한다.
- `native-review/acceptance.json`은 연구용 준비 목록에만 적용된다. 원본 이미지의 재배포 권리는 확인되지 않았고 `productionReady=false`이며 설치 패키지에는 넣지 않는다.
