#!/usr/bin/env bash
# Fabrique livraison/SoundKnob.zip, sans .NET à installer. À lancer depuis la racine du dépôt.
set -e
rm -rf livraison
dotnet publish app -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o livraison/SoundKnob --nologo -v q
rm -f livraison/SoundKnob/*.xml
cp outils/LISEZMOI.txt livraison/SoundKnob/
powershell -NoProfile -Command "Compress-Archive -Path 'livraison\SoundKnob' -DestinationPath 'livraison\SoundKnob.zip' -Force"
