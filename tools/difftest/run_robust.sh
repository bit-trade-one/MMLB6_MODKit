#!/usr/bin/env bash
# 頑丈さのテスト（harness_robust.c。AGENTS.md 6.8）
# 対象のパターン番号に、9 バイトすべてでたらめな値（0〜255）を入れて動かし、次を確かめる:
#   出力が 0〜100 に収まる / 配列の範囲外を読み書きしない / 0 で割らない / 不正なシフトをしない / 止まらない（無限ループしない）
# 使い方: run_robust.sh <firmware フォルダ> <対象のパターン番号（空白区切り）> [ケース数] [シード...]
#   例: run_robust.sh firmware "8" 300 1 2 3
#   mutate.sh から「元フォルダ 変更後フォルダ ...」の形で呼ばれた時は、変更後フォルダを調べる（対象は ROBUST_TYPES）
# 最後の行: RESULT: PASS / RESULT: FAIL（終了コード 0 / 1）
D="$(cd "$(dirname "$0")" && pwd)"
if [ -d "${2:-}" ]; then B="$2"; TYPES="${ROBUST_TYPES:?ROBUST_TYPES is not set}"; N="${ROBUST_CASES:-100}"; SEEDS="1 2"
else B="$1"; TYPES="$2"; N="${3:-300}"; shift 3 || true; SEEDS="${@:-1 2 3}"; fi
LIMIT="${ROBUST_TIME_LIMIT:-300}"   # 1 シードあたりの制限時間（秒）。超えたら無限ループとみなす
MASK=0; for t in $TYPES; do MASK=$((MASK | (1 << t))); done
[ $MASK = 0 ] && { echo "error: no target pattern types"; echo "RESULT: FAIL (no types)"; exit 1; }
W="$D/work_robust"; rm -rf "$W"; mkdir -p "$W"
python -I "$D/gen.py" "$B/main.c" "$B/l_lib.c" "$W/gen.c" || { echo "RESULT: FAIL (gen.py)"; exit 1; }
cp "$B/app.h" "$W/app.h"; cp "$B/l_lib.h" "$W/l_lib.h"; cp "$D/GenericTypeDefs.h" "$W/"
clang -O1 -w -I"$W" -DGENFILE="\"gen.c\"" -DTARGET_MASK=$MASK \
  -fsanitize=bounds,integer-divide-by-zero,shift -fsanitize-trap=all \
  "$D/harness_robust.c" -o "$W/t.exe" || { echo "error: compile failed"; echo "RESULT: FAIL (compile)"; exit 1; }
ok=1
for s in $SEEDS; do
  r=$(timeout "$LIMIT" "$W/t.exe" $s $N 2>"$W/cov_$s.txt"); e=$?
  if [ $e = 124 ]; then
    echo "seed $s: HANG (no result within $LIMIT s: endless loop?)"; ok=0
  elif [ $e -gt 1 ]; then
    echo "seed $s: CRASH (exit $e: out-of-range array index, division by zero or invalid shift)"
    # 落ちたケースの設定を表示する（同じシードで、設定を表示しながら動かし直す）
    timeout "$LIMIT" "$W/t.exe" $s $N v 2>/dev/null | grep '^case' | tail -1 | sed 's/^/  last case: /'
    echo "  settings per channel: [TYPE,NUM,INIT_DELAY,BRIGHTNESS,VALUE1..VALUE5]"
    ok=0
  else
    echo "seed $s: $(echo "$r" | tail -1)  [$(cat "$W/cov_$s.txt")]"
    [ $e = 0 ] || { echo "$r" | head -5; ok=0; }
  fi
done
[ $ok = 1 ] && { echo "RESULT: PASS"; exit 0; } || { echo "RESULT: FAIL"; exit 1; }
