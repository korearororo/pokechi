# 앗차키 제작 중

- 내장 image_gen으로 sheet-v1.png 제작, 보행 수정으로 sheet-v2.png 추가. prompt.txt 및 prompt-v2.txt가 각각 사용 프롬프트다. source.json에 참조와 출력 해시를 보관했다.
- 참조 battle/gen5/0516의 일반 청록색/이로치 푸른 보라색, 크림색 몸, 큰 귀·머리카락·꼬리 형태를 반영했다.
- 첫 시트의 네 걷기 자세가 같은 다리를 앞으로 내미는 모습에 치우쳤다. 수정본은 통과 자세가 개선됐지만1열과3열에서 앞서는 다리의 교대가 충분히 명확하지 않다.
- **미완료:** 보행 수정 및 최종 GIF/실제 재생 검수 필요. acceptance.json이 없으며 prepared 목록에 연결하지 않았다. 단순히 이미지가 생성됐다는 이유로 누락 수에서 제외하지 않는다.

## 3차 수정·검수 완료

- prompt-v3.txt로 걷기3열의 앞/뒤 다리 접지를 지정해 수정했다. sheet-v3.png에서 밝은 가까운 다리가 뒤로, 어두운 먼 다리가 앞으로 나오도록 바뀌어1열과 교대한다. 원본 시트3개와 해시는 보존했다.
- PackageAuthoredSprite.py simipour --sheet sheet-v3.png --adaptive-columns로50px GIF4개/16프레임 생성. 모든 자세·색·경계를 확인했고 VerifyAuthoredSprite.py 검사 통과.
- 실제 PixelPictureBox에서50px/150px 재생 및 왼쪽 반전을 확인하고 검수 창을 종료했다. native-review/acceptance.json에 현재 GIF 해시를 고정하고 prepared에 연결했다.
- 현재 제작본은 승인됐으며 위 미완료 기록은2차 시점의 이력이다. 전체5세대 검수·앱 연결은 별도로 남아 있다.
