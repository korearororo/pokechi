using System;
using System.Threading;
using System.Threading.Tasks;

namespace PokechiDesktop
{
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
                lock (stateLock) { session = saved; pending = progress; }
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
                    session = signedIn; pending = progress;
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
                    session = signedIn; pending = progress;
                }
                return signedIn.UserId;
            }
            finally { network.Release(); }
        }

        internal void Remember(string expectedUser, CloudProgress local)
        {
            var validated = CloudSyncProtocol.Parse(CloudSyncProtocol.Serialize(local), catalog, mode);
            lock (stateLock)
            {
                RequireUser(expectedUser);
                var merged = CloudProgress.Merge(pending, validated);
                if (CloudSyncProtocol.Serialize(merged) == CloudSyncProtocol.Serialize(pending)) return;
                store.SaveProgress(expectedUser, mode, merged);
                pending = merged;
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
                try { received = await Send(outgoing, cancellation).ConfigureAwait(false); }
                catch (CloudRequestException ex)
                {
                    if (ex.StatusCode != 401) throw;
                }
                if (received == null)
                {
                    await RefreshSession(cancellation).ConfigureAwait(false);
                    received = await Send(outgoing, cancellation).ConfigureAwait(false);
                }
                lock (stateLock)
                {
                    RequireUser(expectedUser);
                    var merged = CloudProgress.Merge(pending, received);
                    store.SaveProgress(expectedUser, mode, merged);
                    pending = merged;
                    return CloudProgress.Merge(new CloudProgress(), pending);
                }
            }
            finally { network.Release(); }
        }

        private Task<CloudProgress> Send(CloudProgress outgoing, CancellationToken cancellation)
        {
            return CloudSyncProtocol.Synchronize(outgoing, catalog, mode,
                (revision, snapshot, token) => api.CompareAndSet(mode, revision, snapshot, session, token), cancellation);
        }

        internal async Task SignOut(CancellationToken cancellation)
        {
            await network.WaitAsync(cancellation).ConfigureAwait(false);
            try { lock (stateLock) { store.ClearSession(); session = null; pending = null; } }
            finally { network.Release(); }
        }
    }
}
