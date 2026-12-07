#!/usr/bin/env bash
# PC アプリの「動作を変えない変更」（コメント・無効コードの削除など）の確認用。
# デバッグ情報なしでビルドし、exe のハッシュを app/golden の基準と比べる。使える MSBuild ごとに確認する
#   vs      … Deterministic でビルドし、exe の SHA-256 をそのまま比べる（基準: app/golden/LED_Controller_for_Models_CT.exe.sha256）
#   builtin … Windows 標準のコンパイラは exe が毎回少し変わるので、変わる部分（ビルド時刻・ID）を 0 にしてから比べる
#             （tools/app_normalize.py。基準: app/golden/LED_Controller_for_Models_CT.builtin.sha256）
# 使い方:
#   bash tools/check_app_golden.sh          … 比較する（APP_MSBUILD=vs / builtin で片方だけ）
#   bash tools/check_app_golden.sh --save   … 今のソースの値を基準として保存する（動作確認済みの時だけ）
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
. "$ROOT/tools/app_msbuild.sh"
if [ -n "${APP_MSBUILD:-}" ]; then KINDS=$(app_msbuild_kind) || exit 1; else KINDS="vs builtin"; fi
ok=1; ran=0
for KIND in $KINDS; do
  MSBUILD=$(app_msbuild_path "$KIND")
  if [ -z "$MSBUILD" ]; then echo "  $KIND: MSBuild がないので省略"; continue; fi
  TMP="$(mktemp -d)"; WIN_TMP="$(cygpath -w "$TMP")"
  EXTRA=""; [ "$KIND" = vs ] && EXTRA="/p:Deterministic=true"
  (cd "$ROOT/app" && MSYS_NO_PATHCONV=1 "$MSBUILD" "MMLB6_ConfigTool.csproj" /p:Configuration=Release /p:Platform=x86 \
    $EXTRA /p:DebugType=none /p:DebugSymbols=false \
    "/p:OutDir=$WIN_TMP\\out\\" "/p:BaseIntermediateOutputPath=$WIN_TMP\\obj\\" /t:Rebuild /nologo /v:quiet > "$TMP/build.log" 2>&1)
  EXE="$TMP/out/LED_Controller_for_Models_CT.exe"
  # Windows 標準の MSBuild のメッセージは Shift_JIS なので UTF-8 に変換して表示する
  if [ ! -f "$EXE" ]; then if [ "$KIND" = builtin ]; then iconv -c -f CP932 -t UTF-8 "$TMP/build.log"; else cat "$TMP/build.log"; fi; echo "  $KIND: BUILD FAILED"; ok=0; rm -rf "$TMP"; continue; fi
  if [ "$KIND" = vs ]; then
    H=$(sha256sum "$EXE" | cut -d' ' -f1); G="$ROOT/app/golden/LED_Controller_for_Models_CT.exe.sha256"
  else
    H=$(python -I "$ROOT/tools/app_normalize.py" "$EXE") || { echo "  $KIND: normalize failed"; ok=0; rm -rf "$TMP"; continue; }
    G="$ROOT/app/golden/LED_Controller_for_Models_CT.builtin.sha256"
  fi
  rm -rf "$TMP"; ran=1
  if [ "${1:-}" = "--save" ]; then
    mkdir -p "$(dirname "$G")"; echo "$H" > "$G"; echo "  $KIND: saved $H"
  elif [ -f "$G" ] && [ "$H" = "$(cat "$G")" ]; then
    echo "  $KIND: 一致 ($H)"
  else
    echo "  $KIND: 不一致 (now $H, golden $(cat "$G" 2>/dev/null || echo none))"; ok=0
  fi
done
[ "${1:-}" = "--save" ] && exit 0
[ $ran = 1 ] && [ $ok = 1 ] && echo "APP GOLDEN: IDENTICAL" || { echo "APP GOLDEN: DIFFERENT"; exit 1; }
