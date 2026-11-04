# Supabase Egress 절감 · 2026-11-04

## 확인 범위

- 11월 4일 받은 Supabase 경고 메일: 조직 한도 5.5 GB, 사용 12.64 GB, 유예 종료 11월 6일. 이는 메일 발송 시점의 누적 Egress다.
- 11월 4일 대시보드 확인: Pokechi 조직의 유일한 프로젝트는 `pokechi-sync`이고, 표시된 10월 4일~11월 4일 기간 Egress는 14.108 / 5 GB다. 메일의 5.5 GB와 화면의 5 GB 표기가 달라 현재 조직 화면 수치를 기준으로 기록한다. 11월 3일 차트의 PostgREST 1.023 GB(74.6%), Realtime 356.365 MB(25.4%), Auth 38.725 KB다. 날짜별 비중이며 전체 기간 비중으로 확대 해석하지 않는다. 현재 화면은 11월 6일 종료 유예 기간으로 표시되어 있고 402 제한 적용 상태는 아니다.
- API Gateway 최근 로그에 `/rest/v1/rpc/pokechi_sync`가 약 30초마다 두 건씩 있고 입력 중으로 보이는 구간에는 더 촘촘하게 반복된다. 로그에는 응답 바이트 수가 없어 14.108 GB 중 RPC의 정확한 바이트 기여분은 측정할 수 없다.
- 기존 앱은 로그인 후 변경이 없어도 30초마다 동기화하고, 타이핑 저장은 추가 요청을 만든다. 기존 `pokechi_sync`는 모든 응답에 전체 snapshot을 포함한다. 클라이언트는 호출마다 예상 revision 0부터 시작한다. Realtime은 전체 `pokechi_progress` 행 변경을 구독한다.

## 변경

1. 유휴 확인 주기를 10분으로 변경했다. 전체 행 Realtime 구독을 새 클라이언트에서 시작하지 않는다. 다른 PC의 변경은 다음 확인 또는 계정 창의 **지금 동기화**에서 받는다. 이미 설치된 구버전 앱은 기존 방식으로 동작한다.
2. 성장 경험치 등 변경은 마지막 입력 후 20초 쉬면 서버로 보낸다. 계속 입력해도 첫 미전송 변경 후 최대 5분 안에 시도한다. 새로운 일반/이로치 발견은 즉시 시도한다. 로컬 저장과 계정별 암호화 캐시는 기존처럼 즉시 수행한다. HTTP 402는 10분 뒤 재시도하며 다른 오류는 최대 5분까지 지수 백오프한다.
3. `server/supabase/003_sync_v2.sql`은 구버전 함수와 테이블을 유지한 채 `pokechi_sync_v2`를 추가한다. 서버 revision이 같으면 성공 여부·revision만 응답한다. 다른 경우에만 전체 snapshot을 보내 기존 합집합/XP 최대값 병합을 수행한다. 새 앱은 서버에 v2가 아직 없다는 `PGRST202` 404를 받으면 실행 중에 구버전 RPC로 돌아간다. 앱을 먼저 배포해도 동기화는 계속된다.
4. 새 앱의 Realtime 구독을 중단했다. 이는 사용량 비중을 확인하지 못한 상태에서 전송을 최대한 줄이려는 선택이며, 다중 PC 즉시 반영 대신 최대 10분의 확인 지연이 생긴다. 부화·진화 등 로컬 진행 자체는 그대로다.

## 적용 순서와 남은 검증

1. 사용량 대시보드에서 **조직 전체**와 프로젝트/프리뷰 브랜치별 Egress, 날짜별 Database·Realtime·Auth·Storage 비중을 확인한다. API Gateway 로그에서 `/rest/v1/rpc/pokechi_sync` 호출 빈도를 본다. 로그에는 응답 바이트 수가 없어 호출 횟수와 서비스별 Egress를 함께 해석해야 한다.
2. 서버에 `003_sync_v2.sql`을 11월 4일 SQL Editor로 적용했다. `to_regprocedure`로 신·구 RPC가 모두 존재함을 확인했고, `authenticated` 실행 권한은 true, `anon`은 false다. `pokechi_progress` 행 수는 전후 모두 3이다. 실제 앱 인증 토큰으로 revision 확인·충돌 병합을 호출하는 라이브 계약 검증은 아직 수행하지 않았다. 기존 사용자 계정/저장은 테스트에 사용하지 않는다.
3. 새 앱은 `Pokechi-Setup.exe`로 이 PC에 창 없이 설치했다. 설치 전 `Pokechi.exe` 프로세스가 없음을 확인했고, 설치기 `/verify` 종료 코드 0, 설치 종료 코드 0, 설치된 EXE와 빌드 EXE SHA-256 일치, 설치 전후 사용자 텍스트 저장 2파일의 SHA-256 불변을 확인했다. 앱 창은 실행하지 않았다. 다른 PC의 구버전 앱은 여전히 자주 동기화하므로 실제 절감은 각 PC 업데이트 후 나타난다.
4. 다음 청구 주기에 같은 기간의 서비스별 Egress와 활성 기기 수를 비교한다. 12.64 GB의 과거 사용량은 소급 감소하지 않는다.

실제 앱 화면·라이브 인증 RPC 검증·절감 전후 비교는 아직 하지 않았다. 창 없는 계정/병합 테스트와 전체 설치 파일 빌드, 이 PC의 설치 파일 검증은 통과했다. 실제 앱 창·사용자 저장은 건드리지 않았다.

## 참고

- [Supabase Egress 사용량과 최적화](https://supabase.com/docs/guides/platform/manage-your-usage/egress)
- [Supabase Fair Use 제한과 초기화](https://supabase.com/docs/guides/platform/billing-faq#fair-use-policy)
- [PostgREST 함수 미존재 오류 PGRST202](https://supabase.com/docs/guides/api/rest/postgrest-error-codes)
