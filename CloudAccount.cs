using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PokechiDesktop
{
    internal sealed class CloudRewardClaim
    {
        internal string[] Keys;
        internal bool Revealed;
    }

    // Network operations are serialized, while local progress can continue to
    // arrive during an upload. Callers tag every local update with its account.
    internal sealed class CloudAccount
    {
        private readonly CloudApi api;
        private readonly CloudLocalStore store;
        private readonly PokemonCatalog catalog;
        private readonly string mode;
        private readonly SemaphoreSlim network = new SemaphoreSlim(1, 1);
        private readonly object stateLock = new object();
        private CloudSession session;
        private CloudProgress pending;
        private CloudProgress confirmed;
        private long revision = -1;
        private bool legacySync;

        internal CloudAccount(CloudApi api, CloudLocalStore store, PokemonCatalog catalog, string mode)
        {
            if (mode != "normal" && mode != "gen5-test") throw new ArgumentException("Unknown sync mode");
            this.api = api; this.store = store; this.catalog = catalog; this.mode = mode;
        }
        internal string UserId { get { lock (stateLock) return session == null ? null : session.UserId; } }
        internal CloudSession LiveSession()
        {
            lock (stateLock)
            {
                if (session == null || string.IsNullOrEmpty(session.AccessToken)) return null;
                return new CloudSession { UserId = session.UserId, AccessToken = session.AccessToken,
                    RefreshToken = session.RefreshToken, ExpiresAt = session.ExpiresAt };
            }
        }
        internal CloudProgress Snapshot(string expectedUser)
        {
            lock (stateLock) { RequireUser(expectedUser); return CloudProgress.Merge(new CloudProgress(), pending); }
        }
        private void RequireUser(string expectedUser)
        {
            if (session == null || session.UserId != expectedUser) throw new InvalidOperationException("동기화 계정이 변경됐습니다.");
        }

        // Restore offline first. Refresh happens at the next network sync, so
        // launching without Internet still retains the signed-in account cache.
        internal async Task<bool> Restore(CancellationToken cancellation)
        {
            await network.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                var saved = store.LoadSession();
                if (saved == null) return false;
                var progress = store.LoadProgress(saved.UserId, mode, catalog) ?? new CloudProgress();
                lock (stateLock) { session = saved; pending = progress; confirmed = null; revision = -1; legacySync = false; }
                return true;
            }
            finally { network.Release(); }
        }

        internal async Task<string> SignIn(string email, string password, CancellationToken cancellation)
        {
            await network.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                var signedIn = await api.SignIn(email, password, cancellation).ConfigureAwait(false);
                cancellation.ThrowIfCancellationRequested();
                var progress = store.LoadProgress(signedIn.UserId, mode, catalog) ?? new CloudProgress();
                lock (stateLock)
                {
                    // Signing in again to the current account retains edits made
                    // while its authentication request was in flight.
                    if (session != null && session.UserId == signedIn.UserId) progress = CloudProgress.Merge(progress, pending);
                    store.SaveSession(signedIn);
                    session = signedIn; pending = progress; confirmed = null; revision = -1; legacySync = false;
                }
                return signedIn.UserId;
            }
            finally { network.Release(); }
        }

        // Only the session returned by the authenticated PKCE exchange enters here.
        internal async Task<string> AcceptOAuthSession(CloudSession signedIn, CancellationToken cancellation)
        {
            Guid id;
            if (signedIn == null || !Guid.TryParse(signedIn.UserId, out id) ||
                string.IsNullOrEmpty(signedIn.AccessToken) || string.IsNullOrEmpty(signedIn.RefreshToken))
                throw new ArgumentException("Invalid authenticated session");
            await network.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                cancellation.ThrowIfCancellationRequested();
                var progress = store.LoadProgress(signedIn.UserId, mode, catalog) ?? new CloudProgress();
                lock (stateLock)
                {
                    if (session != null && session.UserId == signedIn.UserId) progress = CloudProgress.Merge(progress, pending);
                    store.SaveSession(signedIn);
                    session = signedIn; pending = progress; confirmed = null; revision = -1; legacySync = false;
                }
                return signedIn.UserId;
            }
            finally { network.Release(); }
        }

        internal bool Remember(string expectedUser, CloudProgress local)
        {
            var validated = CloudSyncProtocol.Parse(CloudSyncProtocol.Serialize(local), catalog, mode);
            lock (stateLock)
            {
                RequireUser(expectedUser);
                var merged = CloudProgress.Merge(pending, validated);
                if (CloudSyncProtocol.Serialize(merged) == CloudSyncProtocol.Serialize(pending)) return false;
                store.SaveProgress(expectedUser, mode, merged);
                pending = merged;
                return true;
            }
        }

        private async Task RefreshSession(CancellationToken cancellation)
        {
            CloudSession original;
            lock (stateLock) original = session;
            var refreshed = await api.Refresh(original.RefreshToken, cancellation).ConfigureAwait(false);
            if (refreshed.UserId != original.UserId) throw new InvalidOperationException("갱신된 로그인 계정이 일치하지 않습니다.");
            lock (stateLock) { store.SaveSession(refreshed); session = refreshed; }
        }

        internal async Task<CloudProgress> Synchronize(string expectedUser, CancellationToken cancellation)
        {
            await network.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                lock (stateLock) RequireUser(expectedUser);
                if (string.IsNullOrEmpty(session.AccessToken) || session.ExpiresAt <= DateTime.UtcNow.AddMinutes(1))
                    await RefreshSession(cancellation).ConfigureAwait(false);
                CloudProgress outgoing = Snapshot(expectedUser);
                CloudProgress received = null;
                CloudProgress serverConfirmed = null;
                long serverRevision = -1;
                try { await Send(outgoing, cancellation, result => { received = result.Progress; serverConfirmed = result.Confirmed; serverRevision = result.Revision; }).ConfigureAwait(false); }
                catch (CloudRequestException ex)
                {
                    if (ex.StatusCode != 401) throw;
                }
                if (received == null)
                {
                    await RefreshSession(cancellation).ConfigureAwait(false);
                    await Send(outgoing, cancellation, result => { received = result.Progress; serverConfirmed = result.Confirmed; serverRevision = result.Revision; }).ConfigureAwait(false);
                }
                lock (stateLock)
                {
                    RequireUser(expectedUser);
                    var merged = CloudProgress.Merge(pending, received);
                    store.SaveProgress(expectedUser, mode, merged);
                    pending = merged;
                    confirmed = serverConfirmed;
                    revision = serverRevision;
                    return CloudProgress.Merge(new CloudProgress(), pending);
                }
            }
            finally { network.Release(); }
        }

        private async Task Send(CloudProgress outgoing, CancellationToken cancellation, Action<CloudSyncProtocol.SyncResult> receive)
        {
            if (!legacySync)
            {
                try
                {
                    receive(await CloudSyncProtocol.SynchronizeV2(outgoing, confirmed, revision, catalog, mode,
                        (version, snapshot, token) => api.SynchronizeV2(mode, version, snapshot, session, token), cancellation).ConfigureAwait(false));
                    return;
                }
                catch (CloudRequestException ex)
                {
                    if (ex.StatusCode != 404 || ex.Code != "PGRST202") throw;
                    // Old servers keep the original RPC until migration 003 is installed.
                    legacySync = true;
                }
            }
            var progress = await CloudSyncProtocol.Synchronize(outgoing, catalog, mode,
                (version, snapshot, token) => api.CompareAndSet(mode, version, snapshot, session, token), cancellation).ConfigureAwait(false);
            receive(new CloudSyncProtocol.SyncResult { Progress = progress, Confirmed = progress, Revision = -1 });
        }

        internal async Task<CloudRewardClaim> ClaimReward(string expectedUser, string[] proposedKeys, CancellationToken cancellation)
        {
            if (mode != "normal") throw new InvalidOperationException("테스트 모드에서는 업데이트 선물을 받을 수 없습니다.");
            await network.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                lock (stateLock) RequireUser(expectedUser);
                if (session.ExpiresAt <= DateTime.UtcNow.AddMinutes(1)) await RefreshSession(cancellation).ConfigureAwait(false);
                string response = null;
                try { response = await api.ClaimReward(proposedKeys, session, cancellation).ConfigureAwait(false); }
                catch (CloudRequestException ex)
                {
                    if (ex.StatusCode != 401) throw;
                }
                if (response == null)
                {
                    await RefreshSession(cancellation).ConfigureAwait(false);
                    response = await api.ClaimReward(proposedKeys, session, cancellation).ConfigureAwait(false);
                }
                var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(response);
                object keysValue, revealedValue;
                if (data == null || !data.TryGetValue("keys", out keysValue) || !(keysValue is IList) ||
                    !data.TryGetValue("revealed", out revealedValue) || !(revealedValue is bool))
                    throw new InvalidDataException("보상 수령 응답 형식이 올바르지 않습니다.");
                var keys = ((IList)keysValue).Cast<object>().Select(value => value as string).ToArray();
                if (keys.Length != 3 || keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != 3 ||
                    keys.Any(key => key == null || catalog.Get(key) == null || catalog.Get(key).Key != key))
                    throw new InvalidDataException("계정의 보상 포켓몬을 확인할 수 없습니다.");
                return new CloudRewardClaim { Keys = keys, Revealed = (bool)revealedValue };
            }
            finally { network.Release(); }
        }

        internal async Task FinishReward(string expectedUser, CancellationToken cancellation)
        {
            await network.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                lock (stateLock) RequireUser(expectedUser);
                if (session.ExpiresAt <= DateTime.UtcNow.AddMinutes(1)) await RefreshSession(cancellation).ConfigureAwait(false);
                bool finished = false;
                try { await api.FinishReward(session, cancellation).ConfigureAwait(false); finished = true; }
                catch (CloudRequestException ex)
                {
                    if (ex.StatusCode != 401) throw;
                }
                if (!finished)
                {
                    await RefreshSession(cancellation).ConfigureAwait(false);
                    await api.FinishReward(session, cancellation).ConfigureAwait(false);
                }
            }
            finally { network.Release(); }
        }

        internal async Task SignOut(CancellationToken cancellation)
        {
            await network.WaitAsync(cancellation).ConfigureAwait(false);
            try { lock (stateLock) { store.ClearSession(); session = null; pending = null; confirmed = null; revision = -1; legacySync = false; } }
            finally { network.Release(); }
        }

        internal async Task<bool> DeleteAccount(string expectedUser, CancellationToken cancellation)
        {
            await network.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                lock (stateLock) RequireUser(expectedUser);
                if (string.IsNullOrEmpty(session.AccessToken) || session.ExpiresAt <= DateTime.UtcNow.AddMinutes(1))
                    await RefreshSession(cancellation).ConfigureAwait(false);
                await api.DeleteAccount(session, cancellation).ConfigureAwait(false);
                // A failed/unsupported server request must never erase the local account.
                lock (stateLock) { session = null; pending = null; confirmed = null; revision = -1; legacySync = false; }
                try { store.ClearSession(); store.ForgetAccount(expectedUser); return true; }
                catch (IOException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
            }
            finally { network.Release(); }
        }
    }
}
