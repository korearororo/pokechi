# 작업 인수인계

## 위치와 작업 순서

- 로컬: `D:\Projects\pokechi`, 브랜치: `codex/roadmap-ui-first`.
- 독립 Windows WinForms 프로젝트다. `D:\Projects\the`의 Unity 프로젝트와 별개다.
- 사용자 순서: 조작 버튼 → 자동 리롤 →5~9세대 자산 완성 →완성한 세대부터 앱 연결. 전설·환상 전용 연출은 제외한다.
- 추가 모습은 기본 종과 지속되는 성별·지역·계절 차이를 포함한다. 전투 중 일시 변신은 제외한다.

## 구현한 기능

- 버전2.1.0: `+`/몬스터볼/`−`를24px WinForms 버튼으로 개선. 호버·눌림·포커스·도움말·접근성 이름 적용.
- 자동 리롤 기본 OFF. 최종 진화/단일 진화 부화 후5초 대기, 저장 성공 후 새 알로 전환한다. 설정·대기 상태 저장, 구버전 저장 호환, 도감 선택 시 대기 해제, 전체 수집 시 정지, 저장 실패 시 보류.
- 현재 실행 앱은 여전히1~4세대493종/553모습이다. 희귀 그룹2%, 이로치1/128 등 기존 규칙을 유지했다. 사용자 저장 파일은 테스트에 사용하지 않았다.

## 그래픽 자산

- 5세대 범위:156종/176모습. 준비된 연구용 자산은165모습/660GIF다.
- 원본에서 변환한157모습/628GIF와 자체 제작·검수한8모습/32GIF를 포함한다.
- 자체 제작 승인: 줄뮤마, 프로토가, 늑골라, 암팰리스, 버프론, 던지미, 앗차키, 유토브. 각 종의 `native-review/acceptance.json`에 실제 검수한 파일 해시를 기록했다.
- 추가 제작11모습/40애니메이션이 남았다. 바오키·제브라이카 관련 출력 거부와 미완성 시트도 기록을 보존했다. 미완성 자료를 완료로 집계하지 않았다.
- `assets/`: 현재 앱 그래픽. `research/gen5-9-sprites/`:5~9세대 조사 원본, 추가 폼, 변환 GIF, 제작 원본/초안/참조 PNG/프롬프트/검수 이미지, 출처·크레딧·라이선스.
- 파일별 목록과 SHA-256은 `research/graphics-inventory.json`. `python tools/VerifyGraphicsInventory.py --require-tracked`로 파일 누락·변조·미추적을 확인한다.
- 이번 게시 시점 그래픽은6,171파일/180,134,695바이트다. 생성 참조 PNG와 검수 프레임 모음도 포함한다.

## 검증과 남은 일

- 앱 회귀 및 자동 리롤19검사 통과. 승인 자산 연결4검사 통과.
- 게시 전 Windows EXE·ZIP·설치 프로그램 재빌드 통과.
- 원본628GIF/3638프레임의 픽셀·팔레트·순서·상대 움직임·시간 비교 통과. 제작32GIF/128프레임의 승인 해시·복사·구조 검사 통과.
- 실제 조작 버튼 및 자동 리롤 표본 검수, 제작8모습의 전체 프레임·50px/150px 표시·좌우 반전 확인.
- 남은 것: 실제 Windows 다중 DPI 입력, 자동 리롤 전체 경계조건 수동 확인, 원본157모습 전체 움직임 검수, 누락 자산 보완,6~9세대 범위 확정/제작, 세대별 카탈로그·진화·이름·테마·저장 연결.
- `ROADMAP.md`와 `research/gen5-9-sprites/FORM_SCOPE.md`에 세부 기록이 있다. 준비 GIF 수를 앱 출시 완료로 해석하지 않는다.

## 재현

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests/run.ps1
python tests/PreparedSpriteTests.py
python tools/VerifyPreparedSprites.py
python tools/VerifyGraphicsInventory.py --require-tracked
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

Python 그래픽 도구는 Pillow가 필요하다. Windows 빌드는.NET Framework C# 컴파일러를 사용한다. 설치 파일/ZIP은 빌드로 재생성하며 Git에서는 제외한다. 사용자 저장·캐시·개인 진단 데이터도 제외한다.
