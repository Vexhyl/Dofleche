# Dofleche

Affiche une flèche vers la prochaine étape d'un itinéraire que tu as saisi. Tu valides chaque étape toi-même.

Le programme ne lit ni l'écran, ni la mémoire du jeu, ni ses échanges réseau, et n'envoie ni clic ni touche au jeu.

## Fonctionnalités

- Une flèche par-dessus le jeu vers la prochaine étape, avec le nombre de cartes et tes notes.
- La commande `/travel` de l'étape suivante copiée automatiquement, prête à coller dans le chat.
- Une liste de tes routes, rangées par catégorie (un métier, par exemple).
- Le partage d'une route avec un code court ou long.
- La reprise à n'importe quelle étape, et le retour à l'étape 1 une fois la route finie.
- Une flèche réglable : couleur, contour, fond, taille, opacité et position.
- Des raccourcis au choix, au clavier ou à la souris.

## Installation

1. Installe le [.NET Desktop Runtime 11](https://dotnet.microsoft.com/download/dotnet/11.0) (x64) s'il n'est pas déjà là.
2. Télécharge `Dofleche.zip` depuis la [dernière version](https://github.com/Vexhyl/Dofleche/releases/latest) et décompresse-le dans un dossier.

Pour mettre à jour, lance `Updater.exe` dans ce même dossier : il télécharge la dernière version, la vérifie et remplace
les fichiers en gardant tes réglages.

## Utilisation

### Suivre une route

1. Lance `Dofleche.exe`.
2. Choisis une route dans la liste, ou écris une position par ligne, par exemple `[4,-18] Banque`. La première ligne est le départ.
   Quand tu choisis une route, la commande pour aller au départ (par exemple `/travel 4 -18`) est copiée : colle-la dans le chat du jeu.
3. Une fois au départ, clique sur « Démarrer l'itinéraire » : la commande de l'étape suivante est copiée.
4. À chaque étape atteinte, clique sur « Étape validée » ou utilise le raccourci : la commande de l'étape suivante est copiée.

Tu peux ainsi rejoindre le départ à ta façon, par un zaap par exemple, sans décaler la suite. Si tu écris la route toi-même, va au départ avant de démarrer.

À la dernière étape, valide encore une fois pour revenir à l'étape 1 : la commande du départ est copiée. Une fois sur place,
clique de nouveau sur « Démarrer l'itinéraire » pour copier celle de l'étape suivante.

Chaque étape est numérotée dans la marge, et celle où tu te trouves est surlignée. Pour reprendre en cours de route, double-clique sur son numéro,
ou écris-le dans la case « Continuer à l'étape » et appuie sur Entrée. Les lignes vides et les commentaires ne comptent pas.

### Lire la flèche

La flèche s'affiche quand l'étape est sur une carte voisine. Au-delà, une tête de dragodinde la remplace, avec le trajet en dessous
(par exemple `← 1   ↑ 2`), sans tenir compte des obstacles. Le jeu doit être en fenêtré ou plein écran fenêtré.

Sous la position s'affiche la note de la carte où tu es, puis la direction et la note de la prochaine étape (par exemple `1 ↑ 2 sauges`).

### Ranger ses routes

Choisis ton dossier de routes dans l'onglet « Options » : ses fichiers `.txt` apparaissent dans une liste déroulante au-dessus de l'itinéraire.
Pour les séparer par catégorie, range-les dans des sous-dossiers (par exemple `Bûcheron\Frênes.txt`) : tu choisis alors d'abord la catégorie, puis la route.

### Partager une route

Clique sur « Partager… » et copie un code, sans envoyer de fichier. Pour importer une route, colle son code dans la même fenêtre.

- Le **code court** (8 caractères) est facile à donner. La route est alors gardée sur le serveur de Dofleche, et toute personne qui a le code peut la lire.
- Le **code long** contient toute la route et marche sans internet. Incomplet ou mal copié, il est refusé.

Tu peux retirer les notes et les commentaires avant de partager. Dofleche ne contacte ce serveur que pour créer ou lire un code court.
Il n'enregistre ni ton adresse IP ni ton nom.

### Raccourcis

| Raccourci par défaut | Action |
|---|---|
| Ctrl+F10 | Étape validée |
| Ctrl+F9 | Étape précédente |
| Ctrl+F8 | Afficher / masquer la flèche |

Ils se changent dans l'onglet « Raccourcis », seuls ou avec Ctrl, Alt ou Maj. Une touche choisie ne marche plus ailleurs tant que Dofleche est ouvert,
sauf F12 et les boutons de souris, qui arrivent aussi au jeu.

### Personnaliser la flèche

Dans l'onglet « Flèche », tu peux choisir la couleur, la taille et l'opacité, retirer le contour noir et retirer le fond noir en gardant
les infos (« Sans fond noir ») ou en les cachant aussi (« Flèche seule »).
Avec « Flèche seule », le trajet (par exemple `← 1   ↑ 2`) reste affiché si l'étape est à plus d'une carte,
et un compteur comme `(2/5)` apparaît quand plusieurs déplacements se suivent dans la même direction.

Pour déplacer la flèche, coche « Déplacer la flèche à la souris » : le fond réapparaît pendant ce temps, pour pouvoir l'attraper.

## Développement

Le serveur des codes courts est dans `serveur` (Cloudflare Workers et D1). `node --test` le teste, `node local.mjs` le lance sur ton PC.
Pour retirer une route, exécute dans la console D1 : `UPDATE routes SET bloquee = 1 WHERE code = 'SON_CODE'`.

Il faut Windows et le SDK .NET 11.

    dotnet run --project tests
    dotnet publish src -c Release -o app
    dotnet publish updater -c Release -o app

Pour publier une version : augmente `Version` dans `Directory.Build.props`, commite, envoie sur GitHub, puis lance `publier.ps1`.
