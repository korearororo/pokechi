# 유토브 제작·검수

- 내장 image_gen으로 제작. prompt.txt와 prompt-v2.txt에 생성·수정 프롬프트, sheet-v1.png/sheet-v2.png에 원본, source.json에 참조와 해시를 보관했다. 참조는 battle/gen5/0520의 일반/이로치 첫 프레임이다.
- 일반 회색/흰 가슴과 이로치 갈색·연두 가슴, 머리깃·꼬리·접힌 날개·발 색을 전체16프레임에서 확인했다. 대기는 비스듬한 자세와 눈 깜박임이며, 걷기는 오른쪽 지상 보행이다.
- 첫 시트는1열과3열의 보행 자세가 비슷하여3열의 다리 배치를 수정했다. 날아가는 동작이나 전체 그림 이동으로 대체하지 않았다.
- PackageAuthoredSprite.py tranquill --sheet sheet-v2.png --adaptive-columns로50px GIF4개를 생성했다. VerifyAuthoredSprite.py의 경계·이진 알파·시간·루프·서로 다른 자세 검사 통과. 원본 및 변환 오차 기록 보존.
- 실제 SpriteReview에서50px/150px 재생과 왼쪽 반전 검수 후 창 종료. native-review/acceptance.json에 승인 GIF 해시를 기록하고 prepared로 동일 복사했다. 전체5세대 검수와 앱 연결은 아직 남아 있다.
