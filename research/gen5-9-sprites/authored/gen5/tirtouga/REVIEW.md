# 프로토가 제작 및 검수

- 내장 image_gen 사용. 최종 프롬프트는 prompt.txt, 출력 원본은 sheet-v1.png. source.json에 도구·참조·SHA-256 기록.
- 기존 battle/gen5/0564의 일반/이로치 첫 프레임을 참조했다. 일반 파란색, 이로치 청록색이며 얼굴 가면과 등껍질을 유지했다.
- PackageAuthoredSprite.py tirtouga --sheet sheet-v1.png로50px GIF4개/16프레임 생성. 공유 팔레트와 이진 알파를 적용했고, 색 변환 오차는 native-review/manifest.json에 기록했다. 원본 출력은 보존했다.
- 각 프레임의 지느러미 자세 변화, 오른쪽 걷기 방향, 몸체·껍질·색, 잘림 여부를 전체16프레임에서 확인했다. 대기는1000ms, 걷기는480ms 반복이다.
- VerifyAuthoredSprite.py tirtouga 통과. 실제 SpriteReview의 PixelPictureBox에서50px/150px 재생, 다음 자세, 왼쪽 반전 확인. 검수 창 종료. 사용자 저장 파일을 사용하지 않았다.
- native-review/acceptance.json에 GIF4개 파일의 해시를 고정하여 세대 통합용 제작본으로 승인했다. 자동 검사는 승인 이후 파일 변경 여부를 확인한다.
- 5세대 전체가 완성된 것은 아니다. 카탈로그/배포 assets에 아직 연결하지 않았다.
