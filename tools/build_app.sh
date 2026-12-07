#!/usr/bin/env bash
# PC 設定アプリのビルド（Release / x86）
# 使い方: bash tools/build_app.sh
#         APP_MSBUILD=builtin bash tools/build_app.sh   … Windows 標準の MSBuild を使う（VS2022 があっても）
# 出力: app/bin/x86/Release/LED_Controller_for_Models_CT.exe（設定アプリの UPDATE ボタン用に official/MMLB_UpdateTool.exe も同じフォルダにコピー）
#
# - MSBuild は VS2022 があればそれを、なければ Windows 標準のものを使う（tools/app_msbuild.sh）
# - 必ず x86 でビルドする（Form1.cs の HID 検出処理が 32bit 前提のため。64bit で動くとデバイスを見つけられない）
# - ターゲットは .NET Framework 4.8（公式アプリ v11 は 4.0）
# - 構成は x86 のみ（AnyCPU は削除済み）
set -eu
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
. "$ROOT/tools/app_msbuild.sh"
KIND=$(app_msbuild_kind); MSBUILD=$(app_msbuild_path "$KIND")
[ -n "$MSBUILD" ] || { echo "MSBuild ($KIND) not found"; exit 1; }
echo "MSBuild ($KIND): $MSBUILD"
# Windows 標準の MSBuild はメッセージを Shift_JIS（コンソールのコードページ）で出すので、UTF-8 に変換して表示する
# （VS2022 の MSBuild は UTF-8 で出す）
set -o pipefail
TOUTF8=cat; [ "$KIND" = builtin ] && TOUTF8="iconv -c -f CP932 -t UTF-8"
cd "$ROOT/app"
MSYS_NO_PATHCONV=1 "$MSBUILD" "MMLB6_ConfigTool.csproj" /p:Configuration=Release /p:Platform=x86 \
  /t:Rebuild /nologo /v:minimal /clp:Summary 2>&1 | $TOUTF8
cp "$ROOT/official/MMLB_UpdateTool.exe" "$ROOT/app/bin/x86/Release/"
echo "OK: $ROOT/app/bin/x86/Release/LED_Controller_for_Models_CT.exe"
