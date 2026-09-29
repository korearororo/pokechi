# 버프론 제작·검수

- 내장 image_gen으로 제작. 최종 프롬프트 prompt.txt, 원본 sheet-v1.png, 참조 및 해시 source.json. 참조는 battle/gen5/0626의 일반/이로치 첫 프레임이다.
- 큰 갈기, 고리가 달린 뿔, 네 다리와 꼬리를 확인했다. 일반 갈색과 이로치 적갈색을 구분한다. 참조 파일의 초록 배경은 생성 자산에 포함하지 않았다.
- PackageAuthoredSprite.py bouffalant --sheet sheet-v1.png --adaptive-columns로50px GIF4개/16프레임 생성. 대기1000ms/걷기480ms, 공유 팔레트와 이진 알파 변환. 원본과 오차 기록 보존.
- VerifyAuthoredSprite.py bouffalant 통과. 전체16프레임에서 뿔·발 경계, 네 다리 보행 자세와 색을 확인했다. SpriteReview 실제50px/150px 재생 및 왼쪽 반전 검수 후 창을 종료했다.
- native-review/acceptance.json은 검수한4GIF 해시를 고정한다. 해당 파일만 prepared/gen5에 동일하게 복사했다. 전체5세대 검수와 앱 연결은 남아 있다.
