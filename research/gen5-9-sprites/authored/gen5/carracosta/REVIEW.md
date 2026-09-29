# 늑골라 제작·검수

- 내장 image_gen으로 제작. prompt.txt에 사용 프롬프트, sheet-v1.png에 생성 원본, source.json에 참조와 해시를 보관했다. 참조는 battle/gen5/0565의 일반/이로치 첫 프레임이다.
- 일반 파란색/이로치 짙은 청록색, 장갑형 껍질·가슴판·큰 앞지느러미와 두 다리 걷기를 전체16자세에서 확인했다.
- 균등4열 분할은 첫 자세의 지느러미가 경계에 닿아 독립 검사에 실패했다. --adaptive-columns로 원본의 투명 열 간격을 찾아 분리하고 공통 크기와 여백을 적용했다. 자세나 몸체를 새로 그리지 않고 변환 범위를 보정했다.
- 재현: `python tools/PackageAuthoredSprite.py carracosta --sheet sheet-v1.png --adaptive-columns`.50×50 GIF4개/16프레임, 대기1000ms/걷기480ms. 원본 보존 및 양자화 오차 기록.
- VerifyAuthoredSprite.py carracosta의 경계·해시·알파·시간·서로 다른 자세 검사 통과. SpriteReview 실제50px/150px 재생과 좌우 반전을 확인하고 창을 종료했다.
- native-review/acceptance.json에 검수한4GIF 해시를 기록했다. 세대 통합용 제작본이며 prepared/gen5에 동일 파일이 복사된다. 전체5세대 및 앱 연결 완료를 뜻하지 않는다.
