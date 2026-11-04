using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PokechiDesktop
{
    internal static class CloudSyncProtocol
    {
        internal sealed class SyncResult
        {
            internal CloudProgress Progress;
            internal CloudProgress Confirmed;
            internal long Revision;
        }
        internal const int MaxBytes = 1024 * 1024;
        private static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = MaxBytes, RecursionLimit = 16 };
        }

        internal static object Encode(CloudProgress progress)
        {
            return new { version = 1, discovered = progress.Discovered.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                shiny = progress.Shiny.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                experience = progress.Experience.OrderBy(x => x.Key, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.Value) };
        }

        internal static string Serialize(CloudProgress progress) { return Serializer().Serialize(Encode(progress)); }

        internal static CloudProgress Parse(string text, PokemonCatalog catalog, string mode)
        {
            return Decode(ReadObject(text), catalog, mode);
        }

        private static Dictionary<string, object> ReadObject(string text)
        {
            if (text == null || Encoding.UTF8.GetByteCount(text) > MaxBytes) throw new InvalidDataException("동기화 데이터 크기가 올바르지 않습니다.");
            var obj = Serializer().DeserializeObject(text) as Dictionary<string, object>;
            if (obj == null) throw new InvalidDataException("동기화 데이터 형식이 올바르지 않습니다.");
            return obj;
        }

        private static bool Allowed(string key, PokemonCatalog catalog, string mode)
        {
            var species = key == null ? null : catalog.Get(key);
            return species != null && species.Key == key && (mode == "normal" || species.Generation == 5);
        }

        private static CloudProgress Decode(Dictionary<string, object> data, PokemonCatalog catalog, string mode)
        {
            if (mode != "normal" && mode != "gen5-test") throw new ArgumentException("Unknown sync mode");
            var result = new CloudProgress();
            // The server's initial row has an empty snapshot.
            if (data.Count == 0) return result;
            object value;
            if (!data.TryGetValue("version", out value) || !(value is int) || (int)value != 1)
                throw new InvalidDataException("이 동기화 기록을 읽으려면 앱 업데이트가 필요합니다.");
            foreach (string field in new[] { "discovered", "shiny" })
            {
                if (!data.TryGetValue(field, out value) || !(value is object[])) throw new InvalidDataException("발견 기록 형식 오류");
                foreach (object entry in (object[])value)
                {
                    string key = entry as string;
                    if (!Allowed(key, catalog, mode)) throw new InvalidDataException("현재 도감에서 지원하지 않는 발견 기록입니다.");
                    (field == "shiny" ? result.Shiny : result.Discovered).Add(key);
                }
            }
            result.Discovered.UnionWith(result.Shiny);
            if (!data.TryGetValue("experience", out value)) throw new InvalidDataException("성장 기록 누락");
            var experience = value as Dictionary<string, object>;
            if (experience == null) throw new InvalidDataException("성장 기록 형식 오류");
            foreach (var item in experience)
            {
                var parts = item.Key.Split('|');
                if (parts.Length != 4 || !Allowed(parts[1], catalog, mode) ||
                    (parts[2] != "normal" && parts[2] != "shiny") || (parts[3] != "egg" && parts[3] != "grown") ||
                    !(item.Value is int) || (int)item.Value < 0)
                    throw new InvalidDataException("성장 기록 형식 오류");
                var path = catalog.GetPath(parts[0]);
                if (path == null || path.Id != parts[0] || path.IndexOf(parts[1]) < 0) throw new InvalidDataException("진화 경로 오류");
                result.Put(item.Key, (int)item.Value);
            }
            return result;
        }

        // Each call owns a snapshot. UI changes arriving during the request must
        // remain pending in the caller and be merged before the next call.
        internal static async Task<CloudProgress> Synchronize(CloudProgress local, PokemonCatalog catalog, string mode,
            Func<long, object, CancellationToken, Task<string>> compareAndSet, CancellationToken cancellation)
        {
            var pending = Parse(Serialize(local), catalog, mode);
            long revision = 0;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                cancellation.ThrowIfCancellationRequested();
                var response = ReadObject(await compareAndSet(revision, Encode(pending), cancellation).ConfigureAwait(false));
                object accepted, serverRevision, snapshot;
                if (!response.TryGetValue("accepted", out accepted) || !(accepted is bool) ||
                    !response.TryGetValue("revision", out serverRevision) || !(serverRevision is int || serverRevision is long) ||
                    !response.TryGetValue("snapshot", out snapshot) || !(snapshot is Dictionary<string, object>))
                    throw new InvalidDataException("동기화 서버 응답 형식 오류");
                long next = Convert.ToInt64(serverRevision);
                if (next < revision) throw new InvalidDataException("동기화 버전이 이전으로 돌아갔습니다.");
                var remote = Decode((Dictionary<string, object>)snapshot, catalog, mode);
                if ((bool)accepted)
                {
                    if (Serialize(pending) != Serialize(remote)) throw new InvalidDataException("서버 저장 확인이 일치하지 않습니다.");
                    return remote;
                }
                pending = CloudProgress.Merge(pending, remote);
                revision = next;
            }
            throw new IOException("다른 기기의 저장과 충돌했습니다. 로컬 기록을 유지하고 다시 시도합니다.");
        }

        // V2 only returns a full snapshot when the server revision differs.
        // Confirmed is the last server state, excluding edits made while the request was in flight.
        internal static async Task<SyncResult> SynchronizeV2(CloudProgress local, CloudProgress confirmed,
            long knownRevision, PokemonCatalog catalog, string mode,
            Func<long, object, CancellationToken, Task<string>> request, CancellationToken cancellation)
        {
            var pending = Parse(Serialize(local), catalog, mode);
            var baseline = confirmed == null ? null : Parse(Serialize(confirmed), catalog, mode);
            long revision = knownRevision;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                cancellation.ThrowIfCancellationRequested();
                bool write = revision >= 0 && (baseline == null || Serialize(pending) != Serialize(baseline));
                var response = ReadObject(await request(revision, write ? Encode(pending) : null, cancellation).ConfigureAwait(false));
                object accepted, serverRevision, snapshot;
                if (!response.TryGetValue("accepted", out accepted) || !(accepted is bool) ||
                    !response.TryGetValue("revision", out serverRevision) || !(serverRevision is int || serverRevision is long))
                    throw new InvalidDataException("동기화 서버 응답 형식 오류");
                long next = Convert.ToInt64(serverRevision);
                if (next < revision) throw new InvalidDataException("동기화 버전이 이전으로 돌아갔습니다.");
                if ((bool)accepted)
                {
                    if (revision < 0 || response.ContainsKey("snapshot")) throw new InvalidDataException("동기화 서버 응답 형식 오류");
                    return new SyncResult { Progress = pending, Confirmed = write ? pending : baseline, Revision = next };
                }
                if (!response.TryGetValue("snapshot", out snapshot) || !(snapshot is Dictionary<string, object>))
                    throw new InvalidDataException("동기화 서버 응답 형식 오류");
                var remote = Decode((Dictionary<string, object>)snapshot, catalog, mode);
                pending = CloudProgress.Merge(pending, remote);
                revision = next;
                baseline = remote;
                if (Serialize(pending) == Serialize(remote))
                    return new SyncResult { Progress = pending, Confirmed = remote, Revision = revision };
            }
            throw new IOException("다른 기기의 저장과 충돌했습니다. 로컬 기록을 유지하고 다시 시도합니다.");
        }
    }
}
