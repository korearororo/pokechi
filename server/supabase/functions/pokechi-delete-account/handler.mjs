// The caller's identity always comes from Auth, never from request parameters.
export async function handleAccountDeletion(request, config, transport = fetch) {
  const reply = (status, body) => new Response(JSON.stringify(body), {
    status, headers: { "Content-Type": "application/json", "Cache-Control": "no-store" },
  });
  if (request.method !== "POST") return reply(405, { code: "method_not_allowed" });
  const authorization = request.headers.get("Authorization") ?? "";
  if (!/^Bearer \S+$/i.test(authorization)) return reply(401, { code: "not_authenticated" });
  if (!config.url?.startsWith("https://") || !config.anonKey || !config.serviceKey)
    return reply(503, { code: "deletion_unavailable" });
  try {
    const text = await request.text();
    if (text.length > 1024) return reply(400, { code: "invalid_confirmation" });
    const body = JSON.parse(text);
    if (!body || Object.keys(body).length !== 1 || body.confirmation !== "delete-my-account")
      return reply(400, { code: "invalid_confirmation" });
    const url = config.url.replace(/\/$/, "");
    const authenticated = await transport(`${url}/auth/v1/user`, {
      headers: { apikey: config.anonKey, Authorization: authorization },
    });
    if (!authenticated.ok) return reply(401, { code: "not_authenticated" });
    const user = await authenticated.json();
    if (!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(user.id ?? ""))
      return reply(401, { code: "not_authenticated" });
    const signedIn = Date.parse(user.last_sign_in_at ?? "");
    if (!Number.isFinite(signedIn) || Date.now() - signedIn > 15 * 60 * 1000 || signedIn > Date.now() + 60_000)
      return reply(403, { code: "recent_login_required" });
    const deleted = await transport(`${url}/auth/v1/admin/users/${encodeURIComponent(user.id)}`, {
      method: "DELETE",
      headers: { apikey: config.serviceKey, Authorization: `Bearer ${config.serviceKey}`, "Content-Type": "application/json" },
      body: JSON.stringify({ should_soft_delete: false }),
    });
    if (!deleted.ok) return reply(502, { code: "deletion_failed" });
    // Existing progress/reward foreign keys are ON DELETE CASCADE.
    return reply(200, { deleted: true, userId: user.id });
  } catch {
    // Never return tokens, upstream payloads, user email, or admin credentials.
    return reply(400, { code: "deletion_failed" });
  }
}
