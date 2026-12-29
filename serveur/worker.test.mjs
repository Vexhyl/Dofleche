import test from "node:test";
import assert from "node:assert/strict";
import worker from "./worker.js";
import { environnement } from "./local.mjs";

// Créés par Dofleche, pour vérifier que les deux contrôles sont identiques.
const ROUTE = "DOF1-AAM1oL01iQBgEgsAgGED";
const BAMBOU = "DOF1-AA6BEsq4zhQTfHMF4Jvc0sIU+DT4GWFKYSAEQvBN8ygbNAD4pRRaUglFlgoBdkAAKA";
const sans = { PARTAGES: 1e9, IMPORTS: 1e9 };
const appel = async (env, method, chemin, body) => {
  const headers = body === undefined ? {} : { "content-length": String(Buffer.byteLength(body)) };
  const r = await worker.fetch(new Request(`https://x.test${chemin}`, { method, body, headers }), env);
  return [r.status, await r.text()];
};

test("partage puis import", async () => {
  const { env, base } = environnement();
  const [status, code] = await appel(env, "POST", "/routes", ROUTE);
  assert.equal(status, 200);
  assert.match(code, /^[2-9A-HJKMNP-Z]{8}$/);
  assert.deepEqual(await appel(env, "GET", `/routes/${code}`), [200, ROUTE]);
  assert.deepEqual(await appel(env, "POST", "/routes", ROUTE), [200, code]);
  assert.equal(base.prepare("SELECT count(*) n FROM routes").get().n, 1);
  assert.notEqual((await appel(env, "POST", "/routes", BAMBOU))[1], code);
});
test("contenus refusés", async () => {
  const { env, base } = environnement(sans);
  for (const mauvais of ["", "bonjour", ROUTE.slice(0, -1), ROUTE + "A", ROUTE.replace("L", "M"), ROUTE + "\n<script>", "DOF1-AAA"])
    assert.equal((await appel(env, "POST", "/routes", mauvais))[0], 400, mauvais);
  assert.equal((await appel(env, "POST", "/routes", "DOF1-" + "A".repeat(6000)))[0], 413);
  assert.equal(base.prepare("SELECT count(*) n FROM routes").get().n, 0);
});
test("codes et adresses inconnus", async () => {
  const { env } = environnement(sans);
  assert.equal((await appel(env, "GET", "/routes/AAAAAAAA"))[0], 404);
  for (const chemin of ["/", "/routes", "/routes/", "/routes/aaaaaaaa", "/routes/AAAAAAA1", "/routes/A'--AAAA"]) assert.equal((await appel(env, "GET", chemin))[0], 404, chemin);
  assert.equal((await appel(env, "DELETE", "/routes/AAAAAAAA"))[0], 404);
});
test("route bloquée", async () => {
  const { env, base } = environnement();
  const [, code] = await appel(env, "POST", "/routes", ROUTE);
  base.prepare("UPDATE routes SET bloquee = 1 WHERE code = ?").run(code);
  assert.equal((await appel(env, "GET", `/routes/${code}`))[0], 410);
  assert.equal((await appel(env, "POST", "/routes", ROUTE))[0], 410);
});
test("deux routes avec le même code", async () => {
  const { env, base } = environnement();
  const [, code] = await appel(env, "POST", "/routes", ROUTE);
  base.prepare("UPDATE routes SET route = 'autre' WHERE code = ?").run(code);
  const [status, second] = await appel(env, "POST", "/routes", ROUTE);
  assert.equal(status, 200);
  assert.notEqual(second, code);
  assert.deepEqual(await appel(env, "GET", `/routes/${second}`), [200, ROUTE]);
});
test("limites", async () => {
  const { env, base } = environnement();
  for (let i = 0; i < 10; i++) assert.equal((await appel(env, "POST", "/routes", ROUTE))[0], 200);
  assert.equal((await appel(env, "POST", "/routes", ROUTE))[0], 429);
  const jour = environnement(sans);
  jour.base.prepare("INSERT INTO compteur VALUES (?, 999)").run(new Date().toISOString().slice(0, 10));
  assert.equal((await appel(jour.env, "POST", "/routes", ROUTE))[0], 200);
  assert.equal((await appel(jour.env, "POST", "/routes", BAMBOU))[0], 429);
  assert.equal((await appel(jour.env, "POST", "/routes", ROUTE))[0], 200, "déjà partagée");
});
test("base en panne", async () => {
  const { env } = environnement();
  env.DB = { prepare: () => { throw new Error("limite"); } };
  assert.equal((await appel(env, "POST", "/routes", ROUTE))[0], 500);
});
