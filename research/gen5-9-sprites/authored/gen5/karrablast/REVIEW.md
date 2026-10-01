# 딱정곤 50px 연구용 자산

- 원본: `completed-17/gen5/0588`의 일반 PMD 대기·걷기와 이로치 근사 재채색본. 일반 PMD 제작자·라이선스는 `pmd/gen5/0588/normal/credits.txt`에 있으며 CC BY-NC 4.0으로 기록되어 있다. 이로치 색은 `battle/gen5/0588`의 보관된 참조와 첫 프레임을 대조했다.
- 2026-10-01 `python tools/PackageCompletedCandidate.py karrablast 588`로 4개 GIF를 변환했다. 전체 원본 동작 프레임을 보존하고 공통 50px 캔버스에 최근접 축소했다. 일반/이로치 모두 정면 대기 6프레임, 오른쪽 걷기 4프레임이다.
- 앱이나 검수 창을 띄우지 않고 `diagnostics/gen5-review/karrablast-completed-candidate.png`의 모든 20프레임을 50px/140px로 확인했다. 걷기 프레임은 원래 PMD의 서로 다른 자세이며, 정지 그림만 흔든 대체본이 아니다. 녹색 이로치와 파란색 일반의 윤곽·색 구분을 확인했다.
- `native-review/acceptance.json`은 위 4GIF의 해시를 고정한다. **연구용 준비 목록 통합만 승인**하며, 이로치 재채색 정확도와 재배포 권리는 최종 앱 출시 전에 별도로 검토한다. `productionReady=false`이고 실제 앱 자산에 연결하지 않는다.
