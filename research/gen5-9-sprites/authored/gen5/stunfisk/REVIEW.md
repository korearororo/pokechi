# 메더 50px 연구용 자산

- 원본: `completed-17/gen5/0618`의 일반/이로치 대기 및 근사 걷기. PMD 대기 제작자·라이선스는 `pmd/gen5/0618/normal/credits.txt`의 CC BY-NC 4.0 기록을 따른다. 색은 보관된 `battle/gen5/0618` 일반/이로치 첫 프레임과 대조했다.
- `python tools/PackageCompletedCandidate.py stunfisk 618`로 원본 후보를 50px GIF로 보관한 뒤, `python tools/AnimateStunfiskFins.py`로 좌우 지느러미 도트를 4가지 다른 크롤링 자세로 직접 그렸다. 원래의 정지 그림 흔들기만으로 완료 처리하지 않는다. 대기1프레임/1000ms, 걷기4프레임/480ms 무한 반복이다.
- 앱 또는 검수 창을 띄우지 않고 `diagnostics/gen5-review/stunfisk-manual-fins.png`의 10프레임을 채팅에서 50px/140px로 확인했다. `python tools/VerifyReviewedSprite.py stunfisk`의 해시·경계·투명도·반복·서로 다른 걷기 자세 검사를 통과했다.
- `native-review/acceptance.json`은 네 GIF의 해시를 고정한다. **연구용 준비 목록 통합만 승인**하며 `productionReady=false`다. 최종 앱 출시 전 원본 권리와 실제 앱 동작 검수는 별개다.

- 2026-10-01 실제 표시가 작아 확대 재검수했다. 원본 대기 몸체21×12픽셀과 앱 대기가 정확히 일치하며 축소·잘림이 없다. 두 색 전체10프레임을1배/4배로 확인했고 자산은 유지한다. runtime-followup/all-frames.png 및 geometry.json 참조.
