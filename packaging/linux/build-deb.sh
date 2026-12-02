#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."
out="$(pwd)/artifacts/linux"
mkdir -p "$out"
stage="$(mktemp -d)"
trap 'rm -rf "$stage"' EXIT
app="$stage/opt/rtlterminal-linux"
mkdir -p "$app" "$stage/DEBIAN" "$stage/usr/bin" "$stage/usr/share/applications" "$stage/usr/share/doc/rtlterminal-linux"
dotnet publish src/RtlTerminal.Desktop -c Release -r linux-x64 --self-contained true -o "$app"
cc -Wall -Wextra -Werror -O2 src/RtlTerminal.Linux/native/pty-helper.c -o "$app/rtl-pty" -lutil
install -m644 LICENSE "$stage/usr/share/doc/rtlterminal-linux/copyright"
install -m644 COPYRIGHT.txt "$stage/usr/share/doc/rtlterminal-linux/COPYRIGHT.txt"
install -m644 packaging/linux/rtlterminal-linux.desktop "$stage/usr/share/applications/"
ln -s /opt/rtlterminal-linux/RtlTerminal.Desktop "$stage/usr/bin/rtlterminal-linux"
cat > "$stage/DEBIAN/control" <<'EOF'
Package: rtlterminal-linux
Version: 0.1.0~alpha1
Architecture: amd64
Maintainer: RtlTerminal Linux contributors
Depends: libc6, libstdc++6, libgcc-s1, libx11-6, libice6, libsm6, libfontconfig1, libssl3t64 | libssl3, libicu74 | libicu76 | libicu77 | libicu78 | libicu79, zlib1g, libxext6, libxrender1, libxi6, libxrandr2
Description: Experimental Persian and Arabic RTL terminal for Linux
EOF
dpkg-deb --root-owner-group --build "$stage" "$out/rtlterminal-linux_0.1.0-alpha1_amd64.deb"
