# SoundKnob

Change de soundboard Soundpad avec le knob du clavier MSI FORGE GK320.

- **Installer** : télécharge `SoundKnob.zip` dans les [Releases](../../releases/latest), extrais-le et lance `SoundKnob.exe`. Windows 10 ou 11, avec [Soundpad](https://www.leppsoft.com/soundpad/en/).
- L'icône rouge près de l'horloge ouvre les réglages, met en pause ou quitte.
- **Tourner** : volume Windows. **Appuyer et tourner** : soundboards. **Garder appuyé** : revoir les sons. **Appui court** : rien, ou muet si tu le choisis.
- **Volume des sons** : tiens la touche choisie dans Réglages > Knob et tourne.
- **Un jeu, une soundboard** : menu « ⋯ » de la soundboard, « Avec un jeu ».
- **Touches** : chaque son peut avoir n'importe quelle touche. Celles du pavé jouent les sons quand Verr Num est éteint.
- Les réglages sont dans `donnees/`, à côté du programme. Pour changer de version, garde ce dossier.
- `mot.txt` à côté du programme (facultatif) : mot affiché au premier lancement, la première ligne sert de titre.

## Dossiers
- `app/` : code (C#, .NET 10, WebView2). `app/ui/index.html`, `app.js`, `app.css` : fenêtre. `app/ui/overlay.html` : affichage en jeu, issu de `design/styles-v2.html`.
- `tests/` : `dotnet run -c Release -- ../knob-test` depuis ce dossier.
- `outils/publier.sh` : fabrique `livraison/SoundKnob.zip`.
- `knob-test/`, `soundpad-test/` : essais préalables.
