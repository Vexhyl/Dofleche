# Dofleche

Affiche une flèche vers la prochaine étape d'un itinéraire que tu as saisi. Tu valides chaque étape toi-même.

Le programme ne lit ni l'écran, ni la mémoire, ni le réseau, et n'envoie ni clic ni touche au jeu.

## Installation

1. Installe le [.NET Desktop Runtime 11](https://dotnet.microsoft.com/download/dotnet/11.0) (x64) s'il n'est pas déjà là.
2. Télécharge `Dofleche.zip` depuis la [dernière version](https://github.com/Vexhyl/Dofleche/releases/latest) et décompresse-le dans un dossier.

Pour mettre à jour, lance `Updater.exe` dans ce même dossier : il télécharge la dernière version, la vérifie et remplace
les fichiers en gardant tes réglages.

## Utilisation

1. Lance `Dofleche.exe`.
2. Écris une position par ligne, par exemple `[4,-18] Zaap`. La première ligne est ta position de départ.
3. Clique sur « Démarrer l'itinéraire ».

Chaque étape est numérotée dans la marge, et celle où tu te trouves est surlignée. Pour reprendre en cours de route, écris son numéro dans la case
« Continuer à l'étape » et appuie sur Entrée : les lignes vides et les commentaires ne comptent pas.
Tu peux aussi double-cliquer sur le numéro d'une étape dans la marge.

Pour changer vite de route, choisis ton dossier de routes dans l'onglet « Options » : ses fichiers `.txt` apparaissent dans une liste
déroulante au-dessus de l'itinéraire. Pour les séparer par métier, range-les dans des sous-dossiers (par exemple `Bûcheron\Frênes.txt`) :
tu choisis alors d'abord la catégorie, puis la route.

Pour partager une route sans envoyer de fichier, clique sur « Partager… » et copie un code. Pour en importer une, colle son code dans la même fenêtre.

- Le **code court** (8 caractères) est facile à donner. La route est alors gardée sur le serveur de Dofleche, et toute personne qui a le code peut la lire.
- Le **code long** contient toute la route et marche sans internet. Incomplet ou mal copié, il est refusé.

Dofleche ne contacte ce serveur que pour créer ou lire un code court. Il n'enregistre ni ton adresse IP ni ton nom.

Les raccourcis se changent dans l'onglet « Raccourcis » seuls ou avec Ctrl, Alt ou Maj. Une touche choisie ne marche plus ailleurs tant que Dofleche est ouvert,
sauf F12 et les boutons de souris, qui arrivent aussi au jeu.

| Raccourci par défaut | Action |
|---|---|
| Ctrl+F10 | Étape validée |
| Ctrl+F9 | Étape précédente |
| Ctrl+F8 | Afficher / masquer la flèche |

Quand tu cliques sur « Démarrer l'itinéraire », la commande pour aller à la première position (par exemple `/travel 4 -18`) est copiée
dans le presse-papiers. Quand tu valides une étape, c'est celle de l'étape suivante. Il te reste à la coller dans le chat du jeu.
À l'arrivée, valide encore une fois pour revenir à l'étape 1.

La flèche s'affiche quand l'étape est sur une carte voisine. Au-delà, une tête de dragodinde la remplace, avec le trajet en dessous
(par exemple `← 1   ↑ 2`), sans tenir compte des obstacles. Le jeu doit être en fenêtré ou plein écran fenêtré.

Sous la position s'affiche la note de la carte où tu es, puis le trajet et la note de la prochaine étape (par exemple `1 ↑ 2 sauges`).

Dans l'onglet « Flèche », tu peux choisir la couleur, retirer le contour noir et retirer le fond noir en gardant
les infos (« Sans fond noir ») ou en les cachant aussi (« Flèche seule »).
Avec « Flèche seule », le trajet (par exemple `← 1   ↑ 2`) reste affiché si l'étape est à plus d'une carte,
et un compteur comme `(2/5)` apparaît quand plusieurs déplacements se suivent dans la même direction.
Le fond réapparaît pendant le déplacement, pour pouvoir attraper la flèche.

## Développement

Le serveur des codes courts est dans `serveur` (Cloudflare Workers et D1). `node --test` le teste, `node local.mjs` le lance sur ton PC.
Pour retirer une route, exécute dans la console D1 : `UPDATE routes SET bloquee = 1 WHERE code = 'SON_CODE'`.

Il faut Windows et le SDK .NET 11.

    dotnet run --project tests
    dotnet publish src -c Release -o app
    dotnet publish updater -c Release -o app

Pour publier une version : augmente `Version` dans `Directory.Build.props`, commite, envoie sur GitHub, puis lance `publier.ps1`.
