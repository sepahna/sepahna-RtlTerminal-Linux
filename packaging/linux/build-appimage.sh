#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."
root="$PWD"
out="$root/artifacts/linux"
mkdir -p "$out"
stage="$(mktemp -d)"
trap 'rm -rf "$stage"' EXIT
appdir="$stage/RtlTerminal.AppDir"
app="$appdir/usr/lib/rtlterminal-linux"
mkdir -p "$app"
dotnet publish src/RtlTerminal.Desktop -c Release -r linux-x64 --self-contained true -o "$app"
cc -Wall -Wextra -Werror -O2 src/RtlTerminal.Linux/native/pty-helper.c -o "$app/rtl-pty" -lutil
install -m644 LICENSE COPYRIGHT.txt "$app/"
install -m644 RtlTerminal.png "$appdir/rtlterminal-linux.png"
sed '/^Exec=/a Icon=rtlterminal-linux' packaging/linux/rtlterminal-linux.desktop > "$appdir/rtlterminal-linux.desktop"
cat > "$appdir/AppRun" <<'EOF'
#!/bin/sh
set -eu
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/lib/rtlterminal-linux/RtlTerminal.Desktop" "$@"
EOF
chmod +x "$appdir/AppRun"
tool="$stage/appimagetool"
curl --fail --location --retry 3 https://github.com/AppImage/appimagetool/releases/download/1.9.1/appimagetool-x86_64.AppImage -o "$tool"
chmod +x "$tool"
ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 "$tool" "$appdir" "$out/RtlTerminal-Linux-0.1.0-alpha.1-x86_64.AppImage"
(cd "$stage"; "$out/RtlTerminal-Linux-0.1.0-alpha.1-x86_64.AppImage" --appimage-extract >/dev/null; test -x squashfs-root/usr/lib/rtlterminal-linux/rtl-pty; test -x squashfs-root/AppRun)
