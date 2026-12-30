# Serveur des codes courts

Il tourne sur Cloudflare Workers, avec une base D1. `node --test` le teste, `node local.mjs` le lance sur ton PC.
Pour retirer une route, exécute dans la console D1 : `UPDATE routes SET bloquee = 1 WHERE code = 'SON_CODE'`.

Pour le mettre en ligne après une modification : `npm install`, puis `npx wrangler deploy`.
