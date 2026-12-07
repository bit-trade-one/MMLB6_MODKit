#!/usr/bin/env bash
# ファーム書き込みツール（コマンドライン）のビルド
# 使い方: bash tools/build_flash.sh            （APP_MSBUILD=builtin で Windows 標準の MSBuild を使う）
# 出力: flash/bin/Release/MMLB6_Flash.exe
# 使い方は flash/README.md、または MMLB6_Flash.exe --help
set -eu
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
. "$ROOT/tools/app_msbuild.sh"
KIND=$(app_msbuild_kind); MSBUILD=$(app_msbuild_path "$KIND")
[ -n "$MSBUILD" ] || { echo "MSBuild ($KIND) not found"; exit 1; }
echo "MSBuild ($KIND): $MSBUILD"
# Windows 標準の MSBuild はメッセージを Shift_JIS で出すので UTF-8 に変換して表示する
set -o pipefail
TOUTF8=cat; [ "$KIND" = builtin ] && TOUTF8="iconv -c -f CP932 -t UTF-8"
cd "$ROOT/flash"
MSYS_NO_PATHCONV=1 "$MSBUILD" "MMLB6_Flash.csproj" /p:Configuration=Release /p:Platform=x86 \
  /t:Rebuild /nologo /v:minimal /clp:Summary 2>&1 | $TOUTF8
echo "OK: $ROOT/flash/bin/Release/MMLB6_Flash.exe"
