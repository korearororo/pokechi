# 9세대 자산 조사 · HAN-284

2026-10-20. 확정 139모습 × 일반/이로치 × 정면 대기/우측/좌측 834조합의 원본 경로·프레임·지연·크기·알파·팔레트·방향·SHA256을 조사했다.

- 확보 원본 구조 631조합, 원본 부족 195조합, 판단 보류 8조합. 구조 정상 전체는 639조합이며 이를 외형 합격으로 표시하지 않는다.
- 보류 8개는 대도각참·복숭악동 양색 좌우 이동의 원본 정적 자세다. 가짜 걷기를 만들지 않고 후속 원본 비교/판정에 남긴다.
- SpriteCollab 고정 원본 경로 872파일의 해시를 보존했다. `metadata/sprite-tracker-source.json`을 기준으로 하며 정확한 폼/성별 경로만 사용한다. 퍼퓨돈 암컷을 수컷으로 대체하거나 코라이돈 이동폼을 기본형태로 잘못 연결하지 않는다.
- 최신 확인 고정 커밋 `209eb143d6f354f40c32f592440d5ba92b2cc36d`에서도 부족/보류 203조합을 재조사했다. 새롭게 확보된 조합은 0개다. 별도 경로·해시로 기록하고 기존 원본을 덮어쓰지 않았다.
- 기존 근사 이로치 재채색본 `completed-17/gen9`와 배틀 참고 GIF 212개는 조사표에서 원본 및 실제 걷기 자산과 구분한다. 배틀 GIF가 없는 14종도 조사 결과이며 원본 미확보를 숨기지 않는다. 홈 이미지가 있어도 도트/걷기 자산 확보로 집계하지 않는다.
- 전체 조합 `visual_review=pending`. 앱과 사용자 저장은 아직 변경하지 않았다. 원본 부족/보류를 원인별로 남기는 조사 단계의 완료이며 자산 준비·실제 창 합격이 아니다.

## 산출물

`gen9-asset-audit.csv`, `gen9-asset-gaps.csv`, `gen9-asset-summary.json`, `gen9-source-plan.json`, `gen9-source-files.json`, `gen9-reference-inventory.json`, `gen9-updated-source-audit.csv`, `gen9-updated-source-manifest.json`.

```powershell
python -X utf8 -B tools/AuditGen9Assets.py --fetch
python -X utf8 -B tests/Gen9AssetAuditTests.py
python -X utf8 -B tools/CollectGen9UpdatedSources.py
```

다음 HAN-285에서 같은 그림체의 indexed follower 원본·공개 일반/이로치 팔레트·원본 애니메이션을 확인하고 부족 조합을 보완한다. 정확한 외형을 입증할 원본이 없는 경우 대상과 이유를 명시하며 완료로 처리하지 않는다.
