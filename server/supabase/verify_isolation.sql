-- Run in the SQL Editor after 001_progress.sql. All fixture rows are rolled back.
-- No passwords, email delivery, or persistent accounts are created.
begin;
create temporary table pokechi_qa_ids(a uuid, b uuid);
insert into pokechi_qa_ids values (gen_random_uuid(), gen_random_uuid());
grant select on pokechi_qa_ids to authenticated;
insert into auth.users(id) select a from pokechi_qa_ids union all select b from pokechi_qa_ids;
set local role authenticated;
select set_config('request.jwt.claim.sub', a::text, true) from pokechi_qa_ids;
do $$
declare reply jsonb;
begin
  reply := public.pokechi_sync('normal', 0, '{"test":"account-a"}'::jsonb);
  if not (reply->>'accepted')::boolean or (reply->>'revision')::bigint <> 1 then
    raise exception 'Initial save failed';
  end if;
  reply := public.pokechi_sync('normal', 0, '{"test":"stale"}'::jsonb);
  if (reply->>'accepted')::boolean or reply->'snapshot'->>'test' <> 'account-a' then
    raise exception 'Stale revision overwrote progress';
  end if;
  reply := public.pokechi_sync('normal', 1, '{"test":"account-a"}'::jsonb);
  if (reply->>'revision')::bigint <> 1 then raise exception 'Replay increased revision'; end if;
  reply := public.pokechi_sync('gen5-test', 0, '{"test":"test-mode"}'::jsonb);
  if (select count(*) from public.pokechi_progress) <> 2 then raise exception 'Mode separation failed'; end if;
  begin
    update public.pokechi_progress set revision = 999;
    raise exception 'Direct update unexpectedly allowed';
  exception when insufficient_privilege then null;
  end;
end $$;
select set_config('request.jwt.claim.sub', b::text, true) from pokechi_qa_ids;
do $$
declare reply jsonb;
begin
  if exists(select 1 from public.pokechi_progress) then raise exception 'Account B can read account A'; end if;
  reply := public.pokechi_sync('normal', 0, '{"test":"account-b"}'::jsonb);
  if not (reply->>'accepted')::boolean or (select count(*) from public.pokechi_progress) <> 1 then
    raise exception 'Account B isolation failed';
  end if;
end $$;
select set_config('request.jwt.claim.sub', a::text, true) from pokechi_qa_ids;
do $$
begin
  if (select snapshot->>'test' from public.pokechi_progress where mode='normal') <> 'account-a' then
    raise exception 'Another account overwrote A';
  end if;
  if (select snapshot->>'test' from public.pokechi_progress where mode='gen5-test') <> 'test-mode' then
    raise exception 'Mode state overwritten';
  end if;
end $$;
reset role;
select 'PASS: account isolation, mode isolation, stale-write rejection, replay stability, direct-write denial. Fixtures rolled back.' as result;
rollback;
