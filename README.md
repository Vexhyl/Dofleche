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

Les raccourcis se changent dans l'onglet « Raccourcis » seuls ou avec Ctrl, Alt ou Maj. Une touche choisie ne marche plus ailleurs tant que Dofleche est ouvert,
sauf F12 et les boutons de souris, qui arrivent aussi au jeu.

| Raccourci par défaut | Action |
|---|---|
| Ctrl+F10 | Étape validée |
| Ctrl+F9 | Étape précédente |
| Ctrl+F8 | Afficher / masquer la flèche |

Quand tu cliques sur « Démarrer l'itinéraire », la commande pour aller à la première position (par exemple `/travel 4 -18`) est copiée
dans le presse-papiers. Quand tu valides une étape, c'est celle de l'étape suivante. Il te reste à la coller dans le chat du jeu.

La flèche donne la direction, sans tenir compte des obstacles. Le jeu doit être en fenêtré ou plein écran fenêtré.

Dans l'onglet « Flèche », tu peux choisir la couleur, retirer le contour noir et cacher le fond et les infos (« Flèche seule »).
Avec « Flèche seule », le trajet (par exemple `← 1   ↑ 2`) reste affiché si l'étape est à plus d'une carte.
Le fond réapparaît pendant le déplacement, pour pouvoir attraper la flèche.

## Développement

Il faut Windows et le SDK .NET 11.

    dotnet run --project tests
    dotnet publish src -c Release -o app
    dotnet publish updater -c Release -o app

Pour publier une version : augmente `Version` dans `Directory.Build.props`, commite, envoie sur GitHub, puis lance `publier.ps1`.
