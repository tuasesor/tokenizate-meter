#!/bin/sh
# Quita Tokenízate-meter de tu usuario. Conserva tus ajustes.
set -eu
datos="$HOME/.local/share"
config="${XDG_CONFIG_HOME:-$HOME/.config}"
rm -f "$datos/applications/tokenizate-meter.desktop" "$config/autostart/tokenizate-meter.desktop"
for f in Tokenizate2 tokenizate-meter.png desinstalar.sh LEEME.md LICENSE THIRD-PARTY-NOTICES.md; do
  rm -f "$datos/tokenizate-meter/$f"
done
rmdir "$datos/tokenizate-meter" 2>/dev/null || true
echo "Desinstalado. Tus ajustes siguen en $config/Tokenizate; bórralos si ya no los quieres."
