-- Install after 001_progress.sql. Keep pokechi_sync for already-installed clients.
-- A null snapshot is a revision check; a stale revision returns the full row
-- so the client can merge it before writing. Successful checks/writes return
-- only the revision, keeping unchanged progress out of Database Egress.
create function public.pokechi_sync_v2(p_mode text, p_expected_revision bigint, p_snapshot jsonb default null)
returns jsonb
language plpgsql security definer set search_path = public, pg_temp
as $$
declare
  owner_id uuid := auth.uid();
  current_row public.pokechi_progress%rowtype;
begin
  if owner_id is null then raise exception 'Authentication required' using errcode = '42501'; end if;
  if p_mode is null or p_mode not in ('normal', 'gen5-test') or
     p_expected_revision is null or p_expected_revision < -1 or
     (p_snapshot is not null and (p_expected_revision < 0 or
       jsonb_typeof(p_snapshot) <> 'object' or octet_length(p_snapshot::text) > 1048576)) then
    raise exception 'Invalid sync request' using errcode = '22023';
  end if;
  insert into public.pokechi_progress(user_id, mode)
    values (owner_id, p_mode) on conflict do nothing;
  select * into current_row from public.pokechi_progress
    where user_id = owner_id and mode = p_mode for update;
  if current_row.revision <> p_expected_revision then
    return jsonb_build_object('accepted', false, 'revision', current_row.revision,
      'snapshot', current_row.snapshot);
  end if;
  if p_snapshot is not null and current_row.snapshot <> p_snapshot then
    update public.pokechi_progress set snapshot = p_snapshot,
      revision = revision + 1, updated_at = now()
      where user_id = owner_id and mode = p_mode returning * into current_row;
  end if;
  return jsonb_build_object('accepted', true, 'revision', current_row.revision);
end;
$$;
revoke all on function public.pokechi_sync_v2(text, bigint, jsonb) from public, anon;
grant execute on function public.pokechi_sync_v2(text, bigint, jsonb) to authenticated;
notify pgrst, 'reload schema';
