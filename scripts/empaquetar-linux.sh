#!/bin/sh
# Arma publish/linux/tokenizate-meter-<versión>-linux-x64.tar.gz. Funciona en Git Bash o Linux.
# Uso: scripts/empaquetar-linux.sh [carpeta ya publicada]
set -eu
cd "$(dirname "$0")/.."
version=$(sed -n 's|.*<Version>\(.*\)</Version>.*|\1|p' src/Tokenizate.Avalonia/Tokenizate.Avalonia.csproj)
nombre="tokenizate-meter-$version-linux-x64"
sal=publish/linux
dir="$sal/$nombre"
rm -rf "$dir"; mkdir -p "$dir"
if [ $# -gt 0 ]; then cp "$1/Tokenizate2" "$dir/"
else dotnet publish src/Tokenizate.Avalonia -c Release -r linux-x64 -o "$dir"; fi
for f in packaging/linux/* LICENSE THIRD-PARTY-NOTICES.md; do tr -d '\r' < "$f" > "$dir/$(basename "$f")"; done
# El cuadro de 256 px es el último del .ico y ya es un PNG.
node -e 'const fs=require("fs"),b=fs.readFileSync(process.argv[1]),i=6+16*(b.readUInt16LE(4)-1),o=b.readUInt32LE(i+12);fs.writeFileSync(process.argv[2],b.subarray(o,o+b.readUInt32LE(i+8)))' \
  src/Tokenizate.Avalonia/Assets/tokenizate.ico "$dir/tokenizate-meter.png"
# Permisos explícitos: en Windows no existen los de Linux.
tarfile="$sal/$nombre.tar"
rm -f "$tarfile" "$tarfile.gz"
set -- --owner=0 --group=0 --numeric-owner -C "$sal"
tar -cf "$tarfile" "$@" --mode=755 --no-recursion "$nombre" "$nombre/Tokenizate2" "$nombre/instalar.sh" "$nombre/desinstalar.sh"
tar -rf "$tarfile" "$@" --mode=644 "$nombre/tokenizate-meter.desktop" "$nombre/tokenizate-meter.png" "$nombre/LEEME.md" "$nombre/LICENSE" "$nombre/THIRD-PARTY-NOTICES.md"
gzip -9n "$tarfile"
(cd "$sal" && sha256sum "$nombre.tar.gz" | tee "$nombre.tar.gz.sha256")
