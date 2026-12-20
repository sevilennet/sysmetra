#!/bin/sh
# Kullanıcıya kurulum (yönetici gerekmez): ~/.local altına.
# Kullanım: install-user.sh <yayınlanmış sevilen-monitor dosyası>
set -e
BIN="${1:?yayınlanmış ikili dosyayı verin}"
HERE="$(cd "$(dirname "$0")" && pwd)"
DEST="$HOME/.local/share/sevilen-monitor"
mkdir -p "$DEST/packaging" "$HOME/.local/bin" "$HOME/.local/share/applications" "$HOME/.local/share/icons/hicolor/256x256/apps"
install -m755 "$BIN" "$DEST/sevilen-monitor"
for f in 70-sevilen-monitor.rules sevilen-monitor-modules.conf sevilen-monitor.sysusers; do install -m644 "$HERE/$f" "$DEST/packaging/$f"; done
install -m755 "$HERE/sevilen-monitor-setup" "$DEST/packaging/sevilen-monitor-setup"
ln -sf "$DEST/sevilen-monitor" "$HOME/.local/bin/sevilen-monitor"
install -m644 "$HERE/../../Assets/icon-256.png" "$HOME/.local/share/icons/hicolor/256x256/apps/sevilen-monitor.png"
sed "s#^Exec=sevilen-monitor#Exec=$DEST/sevilen-monitor#" "$HERE/sevilen-monitor.desktop" > "$HOME/.local/share/applications/sevilen-monitor.desktop"
command -v update-desktop-database >/dev/null && update-desktop-database "$HOME/.local/share/applications" 2>/dev/null || true
command -v kbuildsycoca6 >/dev/null && kbuildsycoca6 >/dev/null 2>&1 || true
echo "Kuruldu: $DEST"
