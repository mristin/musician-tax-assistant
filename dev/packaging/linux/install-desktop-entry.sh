#!/bin/sh
# Add the Musician Tax Assistant to the application menu of the current user, with its icon.
#
# Usage:
#   ./install-desktop-entry.sh              install (or update) the menu entry
#   ./install-desktop-entry.sh --uninstall  remove it again
#
# Only files in your home directory are written:
#   ~/.local/share/applications/musician-tax-assistant.desktop
#   ~/.local/share/icons/hicolor/<size>/apps/musician-tax-assistant.png (and .svg)
# Nothing is downloaded and no administrator rights are needed. Run the script again
# after moving the MusicianTaxAssistant folder.
set -eu

here=$(cd "$(dirname "$0")" && pwd)
data=${XDG_DATA_HOME:-"$HOME/.local/share"}
name=musician-tax-assistant
entry="$data/applications/$name.desktop"
icons="$data/icons/hicolor"
sizes="16 24 32 48 64 128 256 512"

if [ "${1:-}" = "--uninstall" ]; then
    rm -f "$entry" "$icons/scalable/apps/$name.svg"
    for size in $sizes; do
        rm -f "$icons/${size}x${size}/apps/$name.png"
    done
    echo "Removed the menu entry of the Musician Tax Assistant."
    exit 0
fi

if [ ! -x "$here/mtax-desktop" ]; then
    echo "mtax-desktop was not found next to this script ($here)." >&2
    exit 1
fi

for size in $sizes; do
    if [ -f "$here/icons/icon-$size.png" ]; then
        mkdir -p "$icons/${size}x${size}/apps"
        cp "$here/icons/icon-$size.png" "$icons/${size}x${size}/apps/$name.png"
    fi
done
mkdir -p "$icons/scalable/apps" "$(dirname "$entry")"
cp "$here/icons/icon.svg" "$icons/scalable/apps/$name.svg"

# The window class must match StartupWMClass, so that the desktop shows this icon for
# the running window (see X11PlatformOptions.WmClass in src/MusicianTax.Desktop/Program.cs).
cat > "$entry" <<DESKTOP
[Desktop Entry]
Type=Application
Name=Musician Tax Assistant
Comment=Sort, read and check the receipts of a freelance musician offline
Exec="$here/mtax-desktop"
Path=$here
Icon=$name
Terminal=false
Categories=Office;Finance;
StartupWMClass=MusicianTaxAssistant
DESKTOP

# Refresh the caches where the tools exist; the entry works without them, too.
command -v update-desktop-database >/dev/null 2>&1 &&
    update-desktop-database "$data/applications" >/dev/null 2>&1 || true
command -v gtk-update-icon-cache >/dev/null 2>&1 &&
    gtk-update-icon-cache -q -t "$icons" >/dev/null 2>&1 || true

echo "Added the Musician Tax Assistant to the application menu."
