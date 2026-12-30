#!/usr/bin/env bash
# Fabrique livraison/SoundKnob.zip, sans .NET à installer. À lancer depuis la racine du dépôt.
# Avec un mot.txt à la racine, fabrique aussi livraison/SoundKnob-cadeau.zip, à donner en main propre.
set -e
rm -rf livraison
dotnet publish app -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o livraison/SoundKnob --nologo -v q
rm -f livraison/SoundKnob/*.xml
cp outils/LISEZMOI.txt livraison/SoundKnob/
powershell -NoProfile -Command "Compress-Archive -Path 'livraison\SoundKnob' -DestinationPath 'livraison\SoundKnob.zip' -Force"
if [ -f mot.txt ]; then
  cp mot.txt livraison/SoundKnob/
  powershell -NoProfile -Command "Compress-Archive -Path 'livraison\SoundKnob' -DestinationPath 'livraison\SoundKnob-cadeau.zip' -Force"
  rm livraison/SoundKnob/mot.txt
fi
