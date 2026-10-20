# HAN-94 종료 취소 뒤 입력 먹통 수정

## 재현한 결함

종료 요청이 취소되면 **펫 창은 남지만 입력·저장·걷기·동기화가 중단되는 결함**을 수정했다. 이전21d067f 코드로 재현했고, 수정 코드에서 같은 절차가 통과했다. 사용자 과거 제보가 모두 이 경로였는지는 확인하지 못했다.

Windows는 종료 여부를 먼저 질문한 뒤 최종 종료/취소 결과를 알린다. 다른 앱이 종료를 거절하거나 사용자가 종료를 취소할 수 있으므로 이 시점에 실행 기능을 정리하면 안 된다. [WM_QUERYENDSESSION](https://learn.microsoft.com/en-us/windows/win32/shutdown/wm-queryendsession), [WM_ENDSESSION](https://learn.microsoft.com/en-us/windows/win32/shutdown/wm-endsession).

WinForms는 질문 단계에서도 `FormClosing`을 발생시킨다. 기존 `PetWindow.OnFormClosing()`은 여기서 입력 훅을 Dispose하고 타이머를 멈추며 동기화 수명을 취소했다. 뒤에 취소가 와도 창만 살아남고 정리한 기능은 돌아오지 않았다. 이미 Dispose한 입력 감시에는 수동 복구 요청도 적용되지 않는다. 사용자 종료 이벤트 핸들러가 종료를 취소해도 같은 문제가 생겼다.

## 수정

- `OnFormClosing`: 기록을 저장하고 종료 여부 판단을 전달한다. 취소 가능한 단계에서 실행 기능을 정리하지 않는다.
- `OnFormClosed`: 실제 닫힘이 확인됐을 때 `StopRuntime()`으로 정리한다.
- `Dispose`: 직접 해제하는 경우에도 같은 정리를 수행한다. 플래그로 중복 정리를 막고 입력/저장/걷기 타이머와 트레이를 해제한다.
- 키 필터·성장 규칙·저장 형식·동기화 병합 규칙·그래픽은 변경하지 않았다.

## 실패→수정 후 통과

처음 추가한 회귀 검사를 수정 전 제품 소스에서 실행했을 때:

```text
windowAlive=True inputTimer=False saveTimer=False
hookAlive=False registered=False tray=False
FAIL: Shutdown cancellation left visible window with input monitoring stopped
```

수정 후 **180검사**가 통과했다. 실제 로컬 .NET Framework WinForms 창의 핸들에 `WM_QUERYENDSESSION` 후 `WM_ENDSESSION(FALSE)`를 보내 그 창의 실제 종료 이벤트 경로를 실행했다. OS 종료 API·브로드캐스트·다른 프로세스의 창에는 메시지를 보내지 않았다.

검사 범위: 종료/재시작·로그오프·앱 교체 종료 플래그별3회 취소,취소 후 추가 입력/저장,일반 창 종료 취소,최종 종료 확정,직접Dispose2회,정상 종료 후 훅/타이머/트레이 정리. 실제 `CloudWindow.StopCloud`를 포함해 동기화 수명/타이머가 취소 때 살아 있고 확정 종료 때 정리되는지도 확인했다. 키보드 API는 이 자동 검사에서 모의 구현이며, 계정/네트워크는 사용하지 않았다.

## 실제 Windows 입력 비교

같은 `ShutdownNativeQA`의 격리 PetWindow/입력 수신창으로 이전/수정 코드를 각각 실행했다. 키 입력은 Computer Use로 보낸 OS 키 코드 이벤트다. 실제 전역 훅을 거치며 물리 키보드 하드웨어 시험과 구분한다. 이 비교에서는 Cloud 부분 구현을 컴파일에 포함하지 않았다.

| 조건 | 이전21d067f | 수정 코드 |
| --- | --- | --- |
| 종료 요청 전 키1회 | 성장/저장1 | 성장/저장1 |
| 자기 창의 종료 요청→취소 후 | 창 유지,입력 타이머/훅 중단 | 창·입력 타이머·훅 유지 |
| 취소 후 두 번째 키 | 입력창에는 수신,성장/저장1에 머묾 | 성장/저장2로 증가 |

비교 창은 모두 정상 종료했다. 현재 설치본에는 시험용 종료 메시지를 보내지 않았다. 실제 PC 전원 차단·실제 로그오프/종료 취소 화면을 열지 않았다. 같은 WinForms 메시지 처리 경로의 오류와 수정 효과를 직접 검증한 것이다.

## 회귀 및 재현

실행 통과:

- `tests/run.ps1`: 기존8개 모음 + 새 종료 취소180검사. 기존 입력 복구51검사 포함.
- `tests/cloud.ps1`: API/OAuth/병합/DPAPI/계정/실제 PetWindow 모의 서버 회귀 전체.
- `tests/crash-recovery.ps1`: 저장 중 강제 종료12회/78검사. 자동저장 전 미저장 입력 유실은 기존대로 가능하다.
- `tests/gen7-headless.ps1`, `tests/gen5-mode.ps1`: 7세대·기존 세대·전용 모드·저장/선택 회귀.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests/shutdown-cancellation.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build-shutdown-native-qa.ps1
```

두 번째 명령은 루트에 `ShutdownNativeBaseline.exe`와 `ShutdownNativeFixed.exe`를 만든다. 사용자 화면 조작 허용 범위 안에서 한 번에 하나씩 실행하고 종료 전후 키1회씩을 대조한다. `Query + cancel shutdown`은 자기 시험 창에만 종료 질의/취소를 전달한다. 실제 Windows 종료 명령이 아니다.

## 증거와 범위

전체 빌드와 `tests/gen7-package.ps1` 통과: 소스/ZIP4,324파일 일치,7세대789GIF 포함,설치기 내장ZIP 일치. 새 앱 SHA256은 `A1DB21B9DBB92725282C2556C8DDA673F023C7E94BC613654C2F70786B8952F9`,설치기는 `4F91ED41E72E9FFB025A8298DCE0237972159B6F5EC5D44FFD29FA3D62E04E2C`,ZIP은 `85610C37EF11EB85699E9B43BC68CC1D742BABC3BBFD217BC834C8C6B9B50766`이다. 이 새 빌드의 PC 적용은 후속 설치 검증 기록을 따른다.

`research/keyboard-recovery/20261019-shutdown-cancellation.json`에 이전/수정/QA 소스 SHA256과 관찰 결과를 기록했다. 상세 로컬 증거는 Git 제외 `diagnostics/shutdown-native-{baseline,fixed}-*/`에 있다. 개인 저장·인증 정보는 증거 파일에 넣지 않았다.

확인된 종료 취소 결함은 재현·수정·재검수했다. 실제 전원 손실의 디스크 캐시 영향,과거 제보자의 정확한 발생 경로,장기 하드웨어별 재발 여부는 미확인이다. 앞선 UI 지연 중 입력 누락 방지/프로세스 강제 종료 검사와 구분한다.
