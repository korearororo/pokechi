# 암팰리스 제작·검수

- 내장 image_gen으로 제작. 최종 프롬프트 prompt.txt, 원본 sheet-v1.png, 참조 및 해시 source.json. 참조는 battle/gen5/0558의 일반/이로치 첫 프레임이다.
- 일반 주황 몸/갈색 지층 바위, 이로치 연두 몸/회색 바위를 확인했다. 정면 대기와 오른쪽 걷기 각4자세이며 걷기는 다리의 접지·들림이 바뀐다.
- PackageAuthoredSprite.py crustle --sheet sheet-v1.png --adaptive-columns로50px GIF4개/16프레임 생성. 공유 팔레트와 이진 알파 변환, 원본과 오차 기록 보존.
- VerifyAuthoredSprite.py crustle 통과. 전체16프레임에서 바위·눈·집게·다리 경계와 색을 확인했다. SpriteReview 실제50px/150px 재생 및 왼쪽 반전 검수 후 창을 종료했다.
- native-review/acceptance.json은 검수한4GIF 해시를 고정한다. 해당 파일만 prepared/gen5에 동일하게 복사했다. 전체5세대 검수와 앱 연결은 남아 있다.
