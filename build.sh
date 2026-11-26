#!/bin/bash
# Builds build/BabyEpson.app. With --install, also copies it to /Applications.
# Needs the .NET 10 SDK and Xcode (or its command line tools).
set -euo pipefail
cd "$(dirname "$0")"

install=false
for arg in "$@"; do
  case "$arg" in
    --install) install=true ;;
    -h|--help) echo "usage: ./build.sh [--install]"; exit 0 ;;
    *) echo "unknown option: $arg" >&2; exit 2 ;;
  esac
done

arch=$(uname -m)
case "$arch" in
  arm64) rid=osx-arm64 ;;
  x86_64) rid=osx-x64 ;;
  *) echo "unsupported architecture: $arch" >&2; exit 1 ;;
esac

app=build/BabyEpson.app
rm -rf "$app" build/cli build/AppIcon.iconset
mkdir -p "$app/Contents/MacOS" "$app/Contents/Helpers" "$app/Contents/Resources"

echo "Building the scanner tool..."
dotnet publish cli -c Release -r "$rid" -p:PublishAot=true -o build/cli --nologo -v quiet
cp build/cli/babyepson "$app/Contents/Helpers/"

echo "Building the app..."
swift build -c release --product BabyEpson --quiet
cp "$(swift build -c release --show-bin-path)/BabyEpson" "$app/Contents/MacOS/"
cp app/Info.plist "$app/Contents/"

echo "Drawing the icon..."
swift app/icon/make-icon.swift build/AppIcon.iconset
iconutil -c icns build/AppIcon.iconset -o "$app/Contents/Resources/AppIcon.icns"

# Sign with an Apple Development certificate if there is one, so macOS remembers the
# Local Network and Downloads permissions across rebuilds. Otherwise sign ad hoc.
identity=$(security find-identity -v -p codesigning 2>/dev/null | awk '/Apple Development/ { print $2; exit }')
codesign --force --sign "${identity:--}" "$app/Contents/Helpers/babyepson"
codesign --force --sign "${identity:--}" "$app"

echo "Built $app"

if $install; then
  osascript -e 'quit app "BabyEpson"' 2>/dev/null || true
  rm -rf /Applications/BabyEpson.app
  cp -R "$app" /Applications/
  echo "Installed /Applications/BabyEpson.app"
fi
