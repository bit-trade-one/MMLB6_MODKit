#!/usr/bin/env bash
# USB コマンド処理の差分テスト
# 使い方: run_cmd.sh <元の main.c があるフォルダ> <変更後のフォルダ> [ステップ数] [シード...]
D="$(cd "$(dirname "$0")" && pwd)"; A="$1"; B="$2"; N="${3:-300000}"; shift 3 || true; SEEDS="${@:-1 2 3 4 5}"
W="$D/work_cmd"; rm -rf "$W"; mkdir -p "$W"
for v in A B; do
  src=$([ $v = A ] && echo "$A" || echo "$B")
  python -I "$D/gen_cmd.py" "$src/main.c" "$W/gen_$v.c" || exit 1
  cp "$src/app.h" "$W/app.h"; cp "$D/GenericTypeDefs.h" "$W/"
  # A_OUTPUT_TYPE_MAX=8: 元（A）の出力タイプの上限を読み替える（パターンを追加した版と、追加分以外が同じかを比べる）
  if [ $v = A ] && [ -n "${A_OUTPUT_TYPE_MAX:-}" ]; then
    sed -i -E "s/^(#define OUTPUT_TYPE_MAX[[:space:]]+)[0-9]+/\1$A_OUTPUT_TYPE_MAX/" "$W/app.h"
    grep -qE "^#define OUTPUT_TYPE_MAX[[:space:]]+$A_OUTPUT_TYPE_MAX\b" "$W/app.h" || { echo "A_OUTPUT_TYPE_MAX: replace failed"; exit 1; }
  fi
  clang -O1 -w -I"$W" -DGENFILE="\"gen_$v.c\"" "$D/harness_cmd.c" -o "$W/t_$v.exe" || exit 1
done
ok=1
for s in $SEEDS; do
  ra=$("$W/t_A.exe" $s $N 2>/dev/null | tail -1); rb=$("$W/t_B.exe" $s $N 2>/dev/null | tail -1)
  if [ "${ra#final }" = "$ra" ] || [ "${rb#final }" = "$rb" ]; then echo "seed $s: 異常終了 A=[$ra] B=[$rb]"; ok=0; continue; fi
  if [ "$ra" = "$rb" ]; then echo "seed $s: 一致 ($ra)"; else echo "seed $s: 不一致 A=$ra B=$rb"; ok=0; fi
done
[ $ok = 1 ] && echo "RESULT: ALL MATCH" || echo "RESULT: MISMATCH"
