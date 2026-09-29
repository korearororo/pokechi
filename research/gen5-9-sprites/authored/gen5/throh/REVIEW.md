# 던지미 제작·검수

- 내장 image_gen으로 제작. prompt.txt에 최종 프롬프트, sheet-v1.png에 원본, source.json에 참조와 해시를 기록했다. 참조는 battle/gen5/0538의 일반/이로치 첫 프레임이다.
- 일반 붉은 피부와 이로치 주황 피부, 흰 도복·검은 띠·머리 무늬를 확인했다. 대기 손동작과 오른쪽 걷기의 팔·다리 자세를16프레임 전체에서 검수했다.
- PackageAuthoredSprite.py throh --sheet sheet-v1.png --adaptive-columns로50px GIF4개 생성. 원본 및 팔레트 변환 오차를 보존했다. VerifyAuthoredSprite.py throh의 경계·알파·루프·시간·서로 다른 자세 검사 통과.
- 실제 SpriteReview에서50px/150px 재생 및 왼쪽 반전 검수 후 창을 종료했다. native-review/acceptance.json에 검수 파일 해시를 기록하고 prepared/gen5로 동일 파일을 복사했다.
- 전체5세대 움직임 검수와 앱 연결은 아직 남아 있다.
