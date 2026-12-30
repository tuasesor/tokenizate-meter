#!/bin/sh
# Instala Tokenízate-meter solo para tu usuario, sin sudo.
set -eu
origen=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
datos="$HOME/.local/share"
destino="$datos/tokenizate-meter"
case "$HOME" in *[!A-Za-z0-9/._-]*) echo "La ruta de tu carpeta personal tiene caracteres especiales: abre ./Tokenizate2 directamente."; exit 1;; esac
if [ "$origen" = "$destino" ]; then echo "Ejecuta el instalador desde la carpeta descomprimida."; exit 1; fi
mkdir -p "$destino" "$datos/applications"
# Copia y renombra: así también se puede actualizar con el programa abierto.
for f in Tokenizate2 tokenizate-meter.png desinstalar.sh LEEME.md LICENSE THIRD-PARTY-NOTICES.md; do
  cp "$origen/$f" "$destino/$f.nuevo"
  mv -f "$destino/$f.nuevo" "$destino/$f"
done
chmod 755 "$destino/Tokenizate2" "$destino/desinstalar.sh"
sed "s|@CARPETA@|$destino|g" "$origen/tokenizate-meter.desktop" > "$datos/applications/tokenizate-meter.desktop"
echo "Listo. Busca \"Tokenízate-meter\" en tus aplicaciones."
