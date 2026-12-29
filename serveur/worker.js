// Échange une route (son code long, créé par Dofleche) contre un code court, et inversement.
//   POST /routes        corps : code long  ->  code court
//   GET  /routes/CODE                      ->  code long
const ALPHABET = "23456789ABCDEFGHJKMNPQRSTUVWXYZ"; // sans 0, O, 1, I ni L, faciles à confondre
const TAILLE = 8;
const LONGUEUR_MAX = 6000;
const NOUVELLES_PAR_JOUR = 1000; // au pire, la base gratuite met plusieurs semaines à se remplir
const BASE64 = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

export default {
  async fetch(request, env) {
    try {
      const { pathname } = new URL(request.url);
      const ip = request.headers.get("cf-connecting-ip") ?? "";
      if (request.method === "POST" && pathname === "/routes") {
        if (!(await env.PARTAGES.limit({ key: ip })).success) return texte("Trop de partages, attends une minute.", 429);
        return await partager(request, env.DB);
      }
      const code = pathname.match(/^\/routes\/([2-9A-HJKMNP-Z]{8})$/)?.[1];
      if (request.method === "GET" && code) {
        if (!(await env.IMPORTS.limit({ key: ip })).success) return texte("Trop de demandes, attends une minute.", 429);
        return await retrouver(code, env.DB);
      }
      return texte("Introuvable.", 404);
    } catch {
      return texte("Erreur du serveur.", 500); // par exemple la limite gratuite de la base
    }
  },
};

async function partager(request, db) {
  if (Number(request.headers.get("content-length") ?? LONGUEUR_MAX + 1) > LONGUEUR_MAX) return texte("Route trop longue.", 413);
  const route = await request.text();
  if (route.length > LONGUEUR_MAX) return texte("Route trop longue.", 413);
  if (!(await estUneRoute(route))) return texte("Ce n'est pas une route Dofleche.", 400);

  // Le code vient de la route : la partager deux fois donne le même code et ne prend pas plus de place.
  const empreinte = await sha256(route);
  for (let essai = 0; essai < 3; essai++) {
    const code = Array.from(empreinte.slice(essai * TAILLE, (essai + 1) * TAILLE), (o) => ALPHABET[o % ALPHABET.length]).join("");
    const existante = await db.prepare("SELECT route, bloquee FROM routes WHERE code = ?").bind(code).first();
    if (existante?.route === route) return existante.bloquee ? texte("Cette route a été retirée.", 410) : texte(code);
    if (existante) continue; // une autre route a déjà ce code

    const jour = new Date().toISOString().slice(0, 10);
    const total = await db
      .prepare("INSERT INTO compteur VALUES (?, 1) ON CONFLICT (jour) DO UPDATE SET nouvelles = nouvelles + 1 WHERE nouvelles < ? RETURNING nouvelles")
      .bind(jour, NOUVELLES_PAR_JOUR)
      .first();
    if (!total) return texte("Trop de nouvelles routes aujourd'hui.", 429);
    await db.prepare("INSERT OR IGNORE INTO routes (code, route, jour) VALUES (?, ?, ?)").bind(code, route, jour).run();
    return texte(code);
  }
  return texte("Erreur du serveur.", 500);
}

async function retrouver(code, db) {
  const trouvee = await db.prepare("SELECT route, bloquee FROM routes WHERE code = ?").bind(code).first();
  if (!trouvee) return texte("Aucune route n'a ce code.", 404);
  return trouvee.bloquee ? texte("Cette route a été retirée.", 410) : texte(trouvee.route);
}

/** Même contrôle que dans Dofleche (RouteCode.cs) : longueur et somme de contrôle. Le serveur ne garde rien d'autre que des routes. */
async function estUneRoute(texte) {
  const m = texte.match(/^DOF1-([A-Za-z0-9+/]{3})([A-Za-z0-9+/]{5})([A-Za-z0-9+/]+)$/);
  if (!m) return false;
  const [, longueur, somme, corps] = m;
  if ([...longueur].reduce((n, c) => n * 64 + BASE64.indexOf(c), 0) !== corps.length) return false;
  let valeur = new DataView((await sha256(corps)).buffer).getInt32(0, true) & (2 ** 30 - 1);
  let attendue = "";
  for (let i = 0; i < 5; i++, valeur = Math.floor(valeur / 64)) attendue = BASE64[valeur % 64] + attendue;
  return attendue === somme;
}

async function sha256(texte) {
  return new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(texte)));
}

function texte(contenu, status = 200) {
  return new Response(contenu, { status, headers: { "content-type": "text/plain; charset=utf-8", "cache-control": "no-store" } });
}
