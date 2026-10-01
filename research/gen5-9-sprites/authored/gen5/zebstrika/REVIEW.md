# 제브라이카 제작 기록

- 내장 image_gen 사용. 원본 참조는 battle/gen5/0523의 일반/이로치 GIF 첫 프레임. 사용 프롬프트는 prompt.txt, 출력은 sheet-v1.png, 해시는 source.json에 보관했다.
- 4×4 배열에 일반/이로치 대기·걷기16개 자세가 생성됐다. 이로치는 참조의 보라색을 사용했다.
- 걷기 방향이 요청한 오른쪽과 반대인 왼쪽으로 나왔다. prompt-v2.txt로 방향 수정을 요청했지만 도구 출력 안전 검사에서 거부되어 수정본이 없다. 요청 ID: 8fa84bc6-d6cb-4587-89f2-95dce4a32fb7. 동일 요청 재시도나 다른 경로의 우회 처리는 하지 않았다.
- 2026-10-01 후속 수작업: 기존 시트의 왼쪽 걷기를 코드로 좌우 반전하고, 50px 크기에서 색 수와 투명 픽셀을 정리했다. `tools/PolishZebstrika.py`로 일곱 색 계열 팔레트와 1픽셀 외곽선을 수동 지정했다. 원본과 중간 변환본은 보존하고 최종 연구용 GIF는 `native-review/`에 둔다.
- 네 상태 16프레임을 채팅 안에서 50px/확대 이미지로 확인했다. `tools/VerifyReviewedSprite.py zebstrika`가 각 걷기 상태의 서로 다른 자세 4개, 여백, 이진 알파, 해시를 검사한다. `native-review/acceptance.json`은 연구용 준비 승인이며 배포 승인이나 실제 앱에서의 루프 검수는 아니다. `productionReady=false`를 유지한다.
