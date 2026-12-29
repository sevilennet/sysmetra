#!/bin/sh
# Kullanıcıya kurulum (yönetici gerekmez): ~/.local altına.
# Kullanım: packaging/install-user.sh [sysmetra ikilisi]   (kaldırmak için: rm -r ~/.local/share/sysmetra ~/.local/bin/sysmetra ~/.local/share/applications/io.github.sevilennet.SysMetra.desktop)
set -e
BIN="${1:-$(dirname "$0")/../sysmetra}"
HERE="$(cd "$(dirname "$0")" && pwd)"
DEST="$HOME/.local/share/sysmetra"
# Eski ad (Sevilen Monitor) ile yapılmış kullanıcı kurulumunu kaldır; ayarlar ilk açılışta taşınır
rm -rf "$HOME/.local/share/sevilen-monitor"
rm -f "$HOME/.local/bin/sevilen-monitor" "$HOME/.local/share/applications/io.github.sevilennet.SevilenMonitor.desktop" \
      "$HOME/.local/share/icons/hicolor/256x256/apps/io.github.sevilennet.SevilenMonitor.png"
mkdir -p "$DEST/packaging" "$HOME/.local/bin" "$HOME/.local/share/applications" "$HOME/.local/share/icons/hicolor/256x256/apps"
install -m755 "$BIN" "$DEST/sysmetra"
for f in 70-sysmetra.rules sysmetra-modules.conf sysmetra.sysusers; do install -m644 "$HERE/$f" "$DEST/packaging/$f"; done
install -m755 "$HERE/sysmetra-setup" "$DEST/packaging/sysmetra-setup"
ln -sf "$DEST/sysmetra" "$HOME/.local/bin/sysmetra"
ICON="$HERE/../icon.png"; [ -f "$ICON" ] || ICON="$HERE/../../Assets/icon-256.png"
install -m644 "$ICON" "$HOME/.local/share/icons/hicolor/256x256/apps/io.github.sevilennet.SysMetra.png"
sed "s#^Exec=sysmetra#Exec=$DEST/sysmetra#" "$HERE/io.github.sevilennet.SysMetra.desktop" > "$HOME/.local/share/applications/io.github.sevilennet.SysMetra.desktop"
command -v update-desktop-database >/dev/null && update-desktop-database "$HOME/.local/share/applications" 2>/dev/null || true
command -v kbuildsycoca6 >/dev/null && kbuildsycoca6 >/dev/null 2>&1 || true
echo "Kuruldu: $DEST"
