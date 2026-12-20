# Molette YouTube Music

La molette de volume du clavier règle le son de [YouTube Music Desktop App](https://ytmdesktop.app/) au lieu du volume général de Windows.

![Indicateur de volume](docs/apercu.png)

Quand YTMDesktop est ouvert, chaque cran de molette monte ou baisse le volume de l'app dans le mélangeur Windows. Quand il est fermé, la molette retrouve son comportement normal.

## Prérequis

- Windows 10 ou 11
- [YTMDesktop](https://ytmdesktop.app/) v2
- Un clavier dont la molette envoie les touches multimédia standard « Volume + » et « Volume - » (c'est le cas de la plupart des claviers)

Aucune installation supplémentaire : l'app est compilée avec le compilateur C# fourni avec Windows (.NET Framework 4).

## Installation

```powershell
git clone https://github.com/LeVraiMattokDev/molette-ytmusic.git
cd molette-ytmusic
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Le programme est créé dans `bin\MoletteYTMusic.exe`. Copie-le où tu veux et lance-le. Au premier lancement, il s'ajoute au démarrage de Windows.

## Utilisation

L'app vit dans la zone de notification. Clic droit sur l'icône :

- **Volume par cran** : 2, 5 (par défaut) ou 10 %
- **Afficher le volume à l'écran** : le petit bandeau en bas de l'écran
- **Lancer au démarrage de Windows**
- **Quitter**

Les réglages sont enregistrés dans `%APPDATA%\MoletteYTMusic\settings.ini`.

## Limites

- La touche muet n'est pas redirigée, elle coupe toujours le son de tout le PC.
- Si une fenêtre lancée en administrateur est au premier plan, Windows ne transmet pas les touches à l'app et la molette règle le volume général.
- Certains logiciels de clavier (iCUE, G Hub, Synapse...) peuvent remapper la molette sur autre chose que les touches volume. Dans ce cas, il faut lui remettre son action par défaut.

## Fonctionnement

Un hook clavier bas niveau intercepte les touches volume. Un thread à part retrouve chaque seconde les sessions audio du processus `youtube-music-desktop-app` et applique les crans via l'API Core Audio de Windows (`ISimpleAudioVolume`), sans jamais bloquer le clavier.
