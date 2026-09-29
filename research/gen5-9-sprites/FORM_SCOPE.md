# 추가 세대의 모습 범위

## 사용자 결정 (2026-09-29)

기본 종과 지속되는 모습 차이(성별·지역 모습·계절 등)를 포함하고 전투 중 일시 변신은 제외한다. 이후 세대에 추가된 기존 종의 지역 모습도 조사에 포함한다. 전설·환상 전용 파티클은 이번 목표에 포함하지 않는다.

## 5세대 제작 목록

5세대에서 처음 등장한 **156종, 176개 모습**을 `gen5-form-plan.json`에 기록했다. 각 모습의 일반/이로치 대기·걷기를 합치면 704개 애니메이션 항목이다.

기본 종 외 20개 모습은 다음과 같다.

- 켄호로우 암컷
- 배쓰나이 청색근
- 사철록과 바라철록의 여름·가을·겨울 (6개)
- 탱그릴과 탱탱겔 암컷 (2개)
- 토네로스·볼트로스·랜드로스 영물폼 (3개)
- 블랙큐레무·화이트큐레무 (2개)
- 케르디오 각오의 모습
- 게노세크트 아쿠아·번개·블레이즈·프리즈 카세트 (4개)

불비달마 달마모드와 메로엣타 스텝폼은 전투 중 일시 변신이므로 제외한다. 이후 세대에 추가된 백색근 배쓰나이·가라르 불비달마 등은 해당 모습이 처음 등장한 세대에서 처리한다.

## 조사 결과와 검증 수준

- 원래 기본종 156종의 로컬 파일 검사: 624항목 중 568개 프레임 구조 정상, 56개 누락. `gen5-sheet-audit.json` 참조.
- 모습 확장 후 원본 tracker에 없는 대기/걷기 항목: 72개. `gen5-form-plan.json`의 missing 목록 참조. 이는 원본 등록 목록 기준이며 확장 폼의 실제 파일 다운로드 검증은 아직 수행하지 않았다.
- 프레임 구조 정상은 프레임 격자·시간·방향 수·빈 프레임 검사를 뜻한다. 정확한 색상, 해부학, 걷기 동작, 자산 완성 또는 앱 적용을 뜻하지 않는다.
- 모든 `productionReady`는 false이며 시각 검수는 pending이다. 기존 `completed-17`의 재채색/흔들기 대체본도 완료로 승격하지 않았다.
- 6~9세대 `FORM_SCOPE.csv`는 조사 후보 목록이다. 능력/능력치만 다른 모습, 성별 조합과 지속 여부를 추가 검토해야 한다. 확정된 제작 수로 인용하지 않는다.

## 출처와 재현

- [PokeAPI 데이터](https://github.com/PokeAPI/pokeapi/tree/89289e314ae20a34e8159a34a5fe646e656d6149/data/v2/csv): 모습·도감 번호·성별·등장 세대·전투 전용 여부. metadata/sources.json에 URL과 SHA-256 기록.
- [SpriteCollab tracker](https://github.com/PMDCollab/SpriteCollab/blob/53e446556fbe5b63b503da41b38db1ae7a795a5a/tracker.json): 원본 모습 경로·등록 애니메이션·제작자. metadata/sprite-tracker-source.json에 URL과 SHA-256 기록. 이용 조건은 기존 licenses/SpriteCollab-LICENSE.md 및 종별 제작자 기록을 유지한다.
- 연구 자료는 앱 assets와 배포 파일에 연결하지 않았다.

저장소 루트에서 실행:

```powershell
python tools/CollectCatalogMetadata.py
python tools/AuditFutureScope.py
python tools/AuditSpriteSheets.py
python tools/PlanGen5Forms.py
```

메타데이터 다운로드는 저장된 커밋을 재사용한다. 프레임 검사는 Pillow가 필요하다. 나머지 세 스크립트는 Python 표준 라이브러리만 사용한다.

## 2026-09-29 원본 수집·변환 진행

- tools/CollectGen5Forms.py: 추가 폼 포함704애니메이션 항목 중632개 로컬 구조 검증 통과,72개 미확보. 네트워크 오류0. 원본 경로·SHA-256·종별 credits.txt는 gen5-collected-forms.json과 해당 원본 폴더에 보존했다.
- tools/PrepareGen5Sprites.py: 일반/이로치 대기/걷기가 모두 있는157모습의628GIF를 prepared/gen5에 생성했다. 19모습은 일부 또는 전체 원본이 없어 내보내지 않았다.
- 원본 프레임을 새로 그리거나 재채색하지 않는 형식 변환이다. 정면 대기(row0), 오른쪽 걷기(row2), 공통 캔버스와 상대 움직임을 유지했다. XML의1/60초 단위 시간을 GIF의1/100초 단위로 누적 반올림했다.
- tools/VerifyPreparedSprites.py: GIF628개/원본3638프레임의 가시 픽셀·색·알파·프레임 순서·상대 위치·루프·일반/이로치 캔버스·재생 시간 검증 통과. 원본 도트 자체의 정확성 검사와 구분한다.
- 첫 프레임 검수 이미지10장(157모습×4상태) 확인. 결과와 파일 해시는 gen5-visual-review.json. 전체 움직임 검수는 미완료이며 기어르 계열 등 얇은 옆모습의50px 가독성은 후속 확인한다.
- tools/SpriteReview.cs: 현재 앱과 동일한 PixelPictureBox로50px/150px 검수 창을 구성했다. 실제 창에서 어지리더 GIF재생과 줄뮤마 신규 시트의 서로 다른 걷기 프레임·일시정지·다음 프레임 입력을 확인하고 종료했다.
- 신규 줄뮤마는 내장 image_gen으로2개 시트를 제작했으나 최종 파일 규격/픽셀 경계/일반·이로치 윤곽 검수가 남아있다. authored/gen5/blitzle/REVIEW.md 참조. productionReady와 원본 누락 수는 변경하지 않았다.
- 바오키 생성은 출력 안전 검사 거부로 결과 없음. authored/generation-attempts.json에 요청 ID·프롬프트 기록. 다른 서비스/API로 우회하지 않았다.
- 앱 도감과 설치 패키지는 여전히1~4세대다. 이 연구 결과를5세대 완료로 표시하지 않는다.

## 추가 검수 현황

- 기어르·기기어르·기기기어르·프리지오의 걷기는 가독성을 위해 원본 오른쪽 앞 대각선row1을 사용한다. gen5-direction-overrides.json에 명시했다.628GIF/3638원본 프레임 비교 재검사 통과.
- 줄뮤마 및 프로토가 신규 제작 GIF는 각4개/16프레임이며 전체 프레임 및 실제50px/150px 재생·좌우 반전을 검수했다. authored/gen5의 해당 native-review/acceptance.json은 검수한 파일 해시를 고정한다.
- 원본 미확보는 여전히19모습/72애니메이션이다. 이 중2모습의8애니메이션은 자체 제작·검수본이 생겼으므로 **추가 제작이 필요한 대상은17모습/64애니메이션**이다. 기존 원본157모습의 전체 움직임 검수 및5세대 앱 연결은 별도로 남아 있다.
