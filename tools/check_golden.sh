#!/usr/bin/env bash
# 「動作を変えない変更」（名前の変更・コメント整理・使っていないコードの削除など）の確認用。
# firmware を pa / nopa でビルドし、firmware/golden/ の基準 hex とバイト単位で一致するか調べる。
# 使い方: bash tools/check_golden.sh
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
ok=1
for m in pa nopa; do
  bash "$ROOT/tools/build.sh" "$ROOT/firmware" $m || ok=0
  if cmp -s "$ROOT/firmware/out_$m/LEDCtrl.hex" "$ROOT/firmware/golden/LEDCtrl_$m.hex"; then
    echo "  $m: golden と一致"
  else
    echo "  $m: golden と不一致"; ok=0
  fi
done
[ $ok = 1 ] && echo "GOLDEN: IDENTICAL" || { echo "GOLDEN: DIFFERENT"; exit 1; }
