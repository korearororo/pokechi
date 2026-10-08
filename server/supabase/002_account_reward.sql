-- Apply after 001_progress.sql. The reward is global per Auth account, not
-- per machine, installation, or Pokechi play mode.
create table if not exists public.pokechi_reward_claims (
  user_id uuid not null references auth.users(id) on delete cascade,
  reward_id text not null,
  pokemon_keys text[] not null,
  revealed boolean not null default false,
  claimed_at timestamptz not null default now(),
  primary key (user_id, reward_id),
  constraint reward_keys_three check (cardinality(pokemon_keys) = 3)
);
alter table public.pokechi_reward_claims enable row level security;
revoke all on public.pokechi_reward_claims from anon, authenticated;

create or replace function public.pokechi_claim_reward(p_keys text[])
returns jsonb
language plpgsql security definer set search_path = public, pg_temp
as $$
declare
  owner_id uuid := auth.uid();
  claim public.pokechi_reward_claims%rowtype;
  item text;
begin
  if owner_id is null then raise exception 'Authentication required' using errcode = '42501'; end if;
  if p_keys is null or cardinality(p_keys) <> 3 or
     (select count(distinct candidate.value) from unnest(p_keys) as candidate(value)) <> 3 then
    raise exception 'Invalid reward selection' using errcode = '22023';
  end if;
  foreach item in array p_keys loop
    if item is null or item !~ '^[a-z0-9_]{1,64}$' then
      raise exception 'Invalid Pokemon key' using errcode = '22023';
    end if;
  end loop;
  insert into public.pokechi_reward_claims(user_id, reward_id, pokemon_keys)
    values (owner_id, '2026-10-shiny-3', p_keys) on conflict do nothing;
  select * into claim from public.pokechi_reward_claims
    where user_id = owner_id and reward_id = '2026-10-shiny-3';
  return jsonb_build_object('keys', claim.pokemon_keys, 'revealed', claim.revealed);
end;
$$;
revoke all on function public.pokechi_claim_reward(text[]) from public, anon;
grant execute on function public.pokechi_claim_reward(text[]) to authenticated;

create or replace function public.pokechi_finish_reward()
returns jsonb
language plpgsql security definer set search_path = public, pg_temp
as $$
declare
  owner_id uuid := auth.uid();
begin
  if owner_id is null then raise exception 'Authentication required' using errcode = '42501'; end if;
  update public.pokechi_reward_claims set revealed = true
    where user_id = owner_id and reward_id = '2026-10-shiny-3';
  if not found then raise exception 'Reward was not claimed' using errcode = '22023'; end if;
  return jsonb_build_object('revealed', true);
end;
$$;
revoke all on function public.pokechi_finish_reward() from public, anon;
grant execute on function public.pokechi_finish_reward() to authenticated;
