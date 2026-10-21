import assert from "node:assert/strict";
import { handleAccountDeletion } from "../server/supabase/functions/pokechi-delete-account/handler.mjs";

const id = "11111111-1111-4111-8111-111111111111";
const config = { url: "https://example.supabase.co", anonKey: "public", serviceKey: "admin-only-test" };
const request = (body = { confirmation: "delete-my-account" }, token = "Bearer user-token", method = "POST") =>
  new Request("https://example.supabase.co/functions/v1/pokechi-delete-account", {
    method, headers: token ? { Authorization: token } : {}, body: method === "POST" ? JSON.stringify(body) : undefined,
  });
let calls = [];
const transport = async (url, options) => {
  calls.push({ url, options });
  return url.endsWith("/user") ? Response.json({ id, last_sign_in_at: new Date().toISOString() }) : Response.json({ id });
};
assert.equal((await handleAccountDeletion(request(undefined, ""), config, transport)).status, 401);
assert.equal((await handleAccountDeletion(request(undefined, "Bearer token", "GET"), config, transport)).status, 405);
assert.equal((await handleAccountDeletion(request({ confirmation: "delete-my-account", userId: "another-user" }), config, transport)).status, 400);
assert.equal(calls.length, 0);
assert.equal((await handleAccountDeletion(request(), {}, transport)).status, 503);
const success = await handleAccountDeletion(request(), config, transport);
assert.deepEqual(await success.json(), { deleted: true, userId: id });
assert.equal(calls.length, 2);
assert.ok(calls[1].url.endsWith(`/admin/users/${id}`));
assert.equal(calls[0].options.headers.Authorization, "Bearer user-token");
assert.equal(calls[1].options.headers.Authorization, "Bearer admin-only-test");
assert.equal(calls[1].options.method, "DELETE");
calls = [];
const expired = await handleAccountDeletion(request(), config, async () => Response.json({ id, last_sign_in_at: "2000-01-01T00:00:00Z" }));
assert.equal(expired.status, 403);
const denied = await handleAccountDeletion(request(), config, async () => new Response("upstream private details", { status: 401 }));
assert.equal(denied.status, 401);
assert.ok(!(await denied.text()).includes("private"));
const failed = await handleAccountDeletion(request(), config, async (url) => url.endsWith("/user") ?
  Response.json({ id, last_sign_in_at: new Date().toISOString() }) : new Response("secret-token", { status: 500 }));
assert.equal(failed.status, 502);
assert.ok(!(await failed.text()).includes("secret-token"));
console.log("PASS account deletion handler: own authenticated identity, recent login, confirmation, missing config, denied auth, admin failure, no credential disclosure. Mock transport only; no real users deleted.");
