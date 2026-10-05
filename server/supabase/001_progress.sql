-- Apply through the project's migration runner. Never ship a service-role key
-- in the desktop app. Authentication is provided by Supabase Auth.
create table public.pokechi_progress (
  user_id uuid not null references auth.users(id) on delete cascade,
  mode text not null check (mode in ('normal', 'gen5-test')),
  revision bigint not null default 0 check (revision >= 0),
  snapshot jsonb not null default '{}'::jsonb
    check (jsonb_typeof(snapshot) = 'object' and octet_length(snapshot::text) <= 1048576),
  updated_at timestamptz not null default now(),
  primary key (user_id, mode)
);
alter table public.pokechi_progress enable row level security;
revoke all on public.pokechi_progress from anon, authenticated;
grant select on public.pokechi_progress to authenticated;
create policy own_progress on public.pokechi_progress for select to authenticated
  using (user_id = (select auth.uid()));

-- Atomic compare-and-set. On conflict the client merges the returned snapshot
-- with its pending local state and retries; it must not blindly overwrite.
create function public.pokechi_sync(p_mode text, p_expected_revision bigint, p_snapshot jsonb)
returns jsonb
language plpgsql security definer set search_path = public, pg_temp
as $$
declare
  owner_id uuid := auth.uid();
  current_row public.pokechi_progress%rowtype;
  accepted boolean := false;
begin
  if owner_id is null then raise exception 'Authentication required' using errcode = '42501'; end if;
  if p_mode is null or p_mode not in ('normal', 'gen5-test') or
     p_expected_revision is null or p_expected_revision < 0 or
     p_snapshot is null or jsonb_typeof(p_snapshot) <> 'object' or
     octet_length(p_snapshot::text) > 1048576 then
    raise exception 'Invalid sync request' using errcode = '22023';
  end if;
  insert into public.pokechi_progress(user_id, mode)
    values (owner_id, p_mode) on conflict do nothing;
  select * into current_row from public.pokechi_progress
    where user_id = owner_id and mode = p_mode for update;
  if current_row.revision = p_expected_revision then
    if current_row.snapshot <> p_snapshot then
      update public.pokechi_progress set snapshot = p_snapshot,
        revision = revision + 1, updated_at = now()
        where user_id = owner_id and mode = p_mode returning * into current_row;
    end if;
    accepted := true;
  end if;
  return jsonb_build_object('accepted', accepted, 'revision', current_row.revision,
    'snapshot', current_row.snapshot);
end;
$$;
revoke all on function public.pokechi_sync(text, bigint, jsonb) from public, anon;
grant execute on function public.pokechi_sync(text, bigint, jsonb) to authenticated;

-- Realtime delivery still respects the SELECT policy above.
alter publication supabase_realtime add table public.pokechi_progress;
