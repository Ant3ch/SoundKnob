# SoundKnob

Change de soundboard Soundpad avec le knob du clavier MSI FORGE GK320.

- **Installer** : télécharge `SoundKnob.zip` dans les [Releases](../../releases/latest), extrais-le et lance `SoundKnob.exe`. Windows 10 ou 11, avec ou sans [Soundpad](https://www.leppsoft.com/soundpad/en/).
- L'icône près de l'horloge ouvre les réglages, met en pause ou quitte.
- **Tourner** : volume Windows. **Appuyer et tourner** : soundboards. **Garder appuyé** : revoir les sons. **Appui court** : rien, ou muet si tu le choisis.
- **Volume des sons** : tiens la touche choisie dans Réglages > Knob et tourne.
- **Un jeu, une soundboard** : menu « ⋯ » de la soundboard, « Avec un jeu ».
- **Sans Soundpad** : s'il est fermé, SoundKnob joue les fichiers lui-même, et tout se resynchronise à son ouverture. Réglages > Sons > « SoundKnob seul » pour ne plus l'utiliser. Pour que des amis entendent les sons sans Soundpad, il faut un câble audio virtuel.
- **Ajouter des sons** : dépose des fichiers ou un dossier dans la fenêtre. Ce qui est ajouté sans Soundpad lui est envoyé quand il s'ouvre.
- **Apparence** : une image déposée sur une soundboard ou dans Réglages > Affichage, couleurs, police et CSS.
- **Touches** : chaque son peut avoir n'importe quelle touche. Celles du pavé jouent les sons quand Verr Num est éteint.
- Les réglages sont dans `donnees/`, à côté du programme. Pour changer de version, garde ce dossier.
- `mot.txt` à côté du programme (facultatif) : message affiché au premier lancement puis dans Réglages > À propos. La première ligne sert de titre.

Bibliothèques : [NAudio](https://github.com/naudio/NAudio) et [NVorbis](https://github.com/NVorbis/NVorbis) (MIT), [Concentus](https://github.com/lostromb/concentus) (BSD).

## Dossiers
- `app/` : code (C#, .NET 10, WebView2). `app/ui/index.html`, `app.js`, `app.css` : fenêtre. `app/ui/overlay.html` : affichage en jeu, issu de `design/styles-v2.html`.
- `tests/` : `dotnet run -c Release -- ../knob-test` depuis ce dossier.
- `outils/publier.sh` : fabrique `livraison/SoundKnob.zip`.
- `knob-test/`, `soundpad-test/` : essais préalables.
