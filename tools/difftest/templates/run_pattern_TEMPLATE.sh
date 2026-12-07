#!/usr/bin/env bash
# 追加パターンのテストのひな形（実行するスクリプト）
# 使い方（AGENTS.md 4.5）:
#   1. このファイルを tools/difftest/run_pattern_<名前>.sh にコピーする（中身は変えなくてよい。<名前> はファイル名から取る）
#   2. harness_pattern_TEMPLATE.c を tools/difftest/harness_pattern_<名前>.c にコピーし、TODO を埋める
#   3. 変異リストを tools/difftest/mutations_pattern_<名前>.txt に書く（mutations_pattern_TEMPLATE.txt を参照）
#   4. 下の「テストの内容」を、そのパターンの説明に書き換える
#
# テストの内容: （ここに、何を確かめるかを書く）
#
# 追加パターンのテストの決まり（tools/verify_all.sh が自動で見つけて実行する）:
#   - ファイル名: tools/difftest/run_pattern_<名前>.sh、変異リスト: tools/difftest/mutations_pattern_<名前>.txt
#   - 使い方: run_pattern_<名前>.sh <firmware フォルダ> [ケース数] [シード...]
#     mutate.sh から「元フォルダ 変更後フォルダ ...」の形で呼ばれた時は、変更後フォルダを調べる
#   - 最後の行に RESULT: PASS / RESULT: FAIL を出し、終了コードも 0 / 1 にする
# 検出力の確認: RUNNER=run_pattern_<名前>.sh bash tools/difftest/mutate.sh - firmware < tools/difftest/mutations_pattern_<名前>.txt
#   （すべて FAIL になればよい）
D="$(cd "$(dirname "$0")" && pwd)"
NAME="$(basename "$0" .sh)"; NAME="${NAME#run_pattern_}"
if [ -d "${2:-}" ]; then B="$2"; N="${PATTERN_CASES:-1000}"; SEEDS="1 2"
else B="$1"; N="${2:-3000}"; shift 2 || true; SEEDS="${@:-1 2 3}"; fi
H="$D/harness_pattern_$NAME.c"
[ -f "$H" ] || { echo "error: $H not found"; echo "RESULT: FAIL (no harness)"; exit 1; }
W="$D/work_pattern_$NAME"; rm -rf "$W"; mkdir -p "$W"
python -I "$D/gen.py" "$B/main.c" "$B/l_lib.c" "$W/gen.c" || { echo "RESULT: FAIL (gen.py)"; exit 1; }
cp "$B/app.h" "$W/app.h"; cp "$B/l_lib.h" "$W/l_lib.h"; cp "$D/GenericTypeDefs.h" "$W/"
clang -O1 -w -I"$W" -DGENFILE="\"gen.c\"" "$H" -o "$W/t.exe" || { echo "error: compile failed"; echo "RESULT: FAIL (compile)"; exit 1; }
ok=1
for s in $SEEDS; do
  r=$("$W/t.exe" $s $N 2>"$W/cov_$s.txt"); e=$?
  echo "seed $s: $(echo "$r" | tail -1)  [$(cat "$W/cov_$s.txt")]"
  [ $e = 0 ] || { echo "$r" | head -5; ok=0; }
done
[ $ok = 1 ] && { echo "RESULT: PASS"; exit 0; } || { echo "RESULT: FAIL"; exit 1; }
