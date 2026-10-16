# 7세대 51조합 dot 검수 후속 작업 (2026-10-16)

마샤도 머리색은 이후 평상시/전력 상태를 추가 대조해 교정했다. 최신 근거·6조합 비교는 `../marshadow-calm-review/README.md`에 있고, 이 폴더의 이전 매니페스트·비교 이미지는 그곳 `before/`에 보존했다.

51조합은 `key + color + motion + direction` 단위다. 사용자 확정 판정은 유지 6, 수정 36, 보류 9다. dot 원본 942행 검수표와 증거는 `../gen7-dot-review-original/`에 바이트 그대로 보존했다. 원래 51조합의 GIF가 선택한 원본과 모두 일치했으므로 **변환 오류로 분류하지 않는다**. 현재 `../gen7-app-review-matrix.csv`는 각 행의 원래 해시와 현재 해시, 원래 dot 판정·증거, 새 결정 상태를 함께 담는다.

| 대상 | 조합 | 처리 |
|---|---:|---|
| 하랑우탄 일반·이로치 | 6 | 잎부채가 생략된 선택 원본 그대로 유지 |
| 달콤아·달무리나·달코퀸 이로치 | 9 | 짝지은 이로치 참고 PNG의 보라색으로 잎/머리 팔레트만 교정. 원래 알파·프레임·시간 유지 |
| 메테노 코어 7색 이로치 | 21 | 7색 일반 PMD 원본의 동일한 12프레임 형상/타이밍에 기존 작은 이로치 팔레트를 매핑. 공통 검은 계열 색을 유지하고 왼쪽 원본 포즈도 추가 |
| 마샤도 일반·이로치 | 6 | 공통 PMD 형상은 유지하고 평상시 자료에 맞춰 고정된 PMD 일반/이로치 머리 팔레트 적용. 미세한 색 차이 유지 |
| 알로라 모래두지·고지 이로치 | 6 | 원본과 참고색 충돌, GIF 유지/판단 보류 |
| 메테노 유성폼 이로치 | 3 | 은색 SpriteCollab 원본과 갈색 참고자료 충돌, GIF 유지/판단 보류 |

소스는 `gen7-prepared-manifest.json`에 해시로 고정된 PMD/SpriteCollab/follower 원본이다. 색상 참고는 `gen7-reference-manifest.json`에 해시와 URL로 고정된 [PokeAPI sprites](https://github.com/PokeAPI/sprites) PNG다. 메테노 12프레임 포즈는 [SpriteCollab](https://github.com/PMDCollab/SpriteCollab) 계열의 이미 준비된 일반색 원본을 사용했다. 새로운 외곽선·도트는 그리지 않았다. 원래 prepared GIF 782개는 변경하지 않았다.

`manifest.json`은 수정 결과 GIF 33개(기존 26개 교체·왼쪽 7개 추가)의 입력/출력 SHA-256, 프레임, 지속 시간 및 방법을 기록한다. `before-after-{plants,minior,marshadow}.png`와 `comparison-manifest.json`은 같은 배율의 변경 전후 정면/걷기 첫·중간 프레임 비교다. 재현: `python -X utf8 -B tools/CorrectGen7ReviewAssets.py` → `python -X utf8 -B tools/PromoteGen7Assets.py` → `python -X utf8 -B tools/VerifyGen7ReviewCorrections.py`.

창 없는 검사와 로컬 빌드는 통과했다. 수정 36조합의 dot 재검수, 보류 9조합의 정확한 폼·상태 자료 판정, Windows 네이티브 WinForms/DPI·실시간 동작 검수는 남아 있다. 이 자료는 공개 재배포 권리 승인을 뜻하지 않는다.
