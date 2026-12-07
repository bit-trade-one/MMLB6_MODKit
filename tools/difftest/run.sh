#!/usr/bin/env bash
# 使い方: run.sh <元の main.c があるフォルダ> <変更後のフォルダ> [ステップ数] [シード...]
#   EXCLUDE_TYPES="3 5" … そのパターン番号を比べない（わざと変更した既存パターン。tools/difftest/changed_patterns.txt。AGENTS.md 6.8）
D="$(cd "$(dirname "$0")" && pwd)"; A="$1"; B="$2"; N="${3:-1000000}"; shift 3 || true; SEEDS="${@:-1 2 3 4 5}"
EXMASK=0; for t in ${EXCLUDE_TYPES:-}; do EXMASK=$((EXMASK | (1 << t))); done
[ $((EXMASK & 1)) = 0 ] || { echo "error: type 0 (none) cannot be excluded"; exit 1; }
W="$D/work"; rm -rf "$W"; mkdir -p "$W"
for v in A B; do
  src=$([ $v = A ] && echo "$A" || echo "$B")
  python -I "$D/gen.py" "$src/main.c" "$src/l_lib.c" "$W/gen_$v.c"
  cp "$src/app.h" "$W/app.h"; cp "$src/l_lib.h" "$W/l_lib.h"
  cp "$D/GenericTypeDefs.h" "$W/"
  clang -O1 -w -I"$W" -DGENFILE="\"gen_$v.c\"" -DEXCLUDE_MASK=$EXMASK "$D/harness.c" -o "$W/t_$v.exe"
done
ok=1
for s in $SEEDS; do
  ra=$("$W/t_A.exe" $s $N | tail -1); ea=$?; rb=$("$W/t_B.exe" $s $N | tail -1); eb=$?
  if [ "${ra#final }" = "$ra" ] || [ "${rb#final }" = "$rb" ]; then echo "seed $s: 異常終了 A=[$ra] B=[$rb]"; ok=0; continue; fi
  if [ "$ra" = "$rb" ]; then echo "seed $s: 一致 ($ra)"; else echo "seed $s: 不一致 A=$ra B=$rb"; ok=0; fi
done
[ $ok = 1 ] && echo "RESULT: ALL MATCH" || echo "RESULT: MISMATCH"
