#!/bin/sh
# Kullanıcıya kurulum (yönetici gerekmez): ~/.local altına.
# Kullanım: packaging/install-user.sh [sevilen-monitor ikilisi]   (kaldırmak için: rm -r ~/.local/share/sevilen-monitor ~/.local/bin/sevilen-monitor ~/.local/share/applications/io.github.sevilennet.SevilenMonitor.desktop)
set -e
BIN="${1:-$(dirname "$0")/../sevilen-monitor}"
HERE="$(cd "$(dirname "$0")" && pwd)"
DEST="$HOME/.local/share/sevilen-monitor"
mkdir -p "$DEST/packaging" "$HOME/.local/bin" "$HOME/.local/share/applications" "$HOME/.local/share/icons/hicolor/256x256/apps"
install -m755 "$BIN" "$DEST/sevilen-monitor"
for f in 70-sevilen-monitor.rules sevilen-monitor-modules.conf sevilen-monitor.sysusers; do install -m644 "$HERE/$f" "$DEST/packaging/$f"; done
install -m755 "$HERE/sevilen-monitor-setup" "$DEST/packaging/sevilen-monitor-setup"
ln -sf "$DEST/sevilen-monitor" "$HOME/.local/bin/sevilen-monitor"
ICON="$HERE/../icon.png"; [ -f "$ICON" ] || ICON="$HERE/../../Assets/icon-256.png"
install -m644 "$ICON" "$HOME/.local/share/icons/hicolor/256x256/apps/io.github.sevilennet.SevilenMonitor.png"
sed "s#^Exec=sevilen-monitor#Exec=$DEST/sevilen-monitor#" "$HERE/io.github.sevilennet.SevilenMonitor.desktop" > "$HOME/.local/share/applications/io.github.sevilennet.SevilenMonitor.desktop"
command -v update-desktop-database >/dev/null && update-desktop-database "$HOME/.local/share/applications" 2>/dev/null || true
command -v kbuildsycoca6 >/dev/null && kbuildsycoca6 >/dev/null 2>&1 || true
echo "Kuruldu: $DEST"
