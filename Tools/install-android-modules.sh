#!/bin/bash
# One-time helper: unpack Unity Android SDK/NDK/OpenJDK zips into the editor.
set -u
AP="/c/Users/Owner/Unity/6000.0.85f2/Editor/Data/PlaybackEngines/AndroidPlayer"
MODS="/c/Users/Owner/AppData/Local/Temp/unity-dl/mods"
TMP="/c/Users/Owner/AppData/Local/Temp/unity-dl/extract"
mkdir -p "$AP/SDK/build-tools" "$AP/SDK/platforms" "$TMP"

echo "[1/6] OpenJDK"
mkdir -p "$AP/OpenJDK" && unzip -q -o "$MODS/openjdk.zip" -d "$AP/OpenJDK" && echo OPENJDK_OK

echo "[2/6] NDK"
rm -rf "$TMP/ndk" && mkdir -p "$TMP/ndk" && unzip -q -o "$MODS/ndk.zip" -d "$TMP/ndk" && rm -rf "$AP/NDK" && mv "$TMP/ndk/android-ndk-r27c" "$AP/NDK" && echo NDK_OK

echo "[3/6] Build tools"
rm -rf "$TMP/bt" && mkdir -p "$TMP/bt" && unzip -q -o "$MODS/buildtools.zip" -d "$TMP/bt" && rm -rf "$AP/SDK/build-tools/36.0.0" && mv "$TMP/bt/android-16" "$AP/SDK/build-tools/36.0.0" && echo BT_OK

echo "[4/6] Platform tools"
unzip -q -o "$MODS/platformtools.zip" -d "$AP/SDK" && echo PT_OK

echo "[5/6] Platforms"
unzip -q -o "$MODS/platform36.zip" -d "$AP/SDK/platforms" && echo P36_OK
unzip -q -o "$MODS/platform35.zip" -d "$AP/SDK/platforms" && echo P35_OK

echo "[6/6] Summary"
ls "$AP"; echo "--- SDK"; ls "$AP/SDK"; echo "--- build-tools"; ls "$AP/SDK/build-tools"; echo "--- platforms"; ls "$AP/SDK/platforms"; echo "--- NDK"; ls "$AP/NDK" | head -8; echo "--- jdk bin"; ls "$AP/OpenJDK/bin" | grep -E "^java" | head -3
