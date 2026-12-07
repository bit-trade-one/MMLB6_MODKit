#!/usr/bin/env bash
# 差分テストの検出力チェック: 変更後ソースの main.c にわざとバグを入れ、テストで不一致になるか確かめる
# 使い方: [RUNNER=run_cmd.sh] mutate.sh <元フォルダ> <変更後フォルダ> < 変異リスト
#   変異リストは 1 行に「置換前|置換後|何個目」（main.c の中の何個目の出現を置き換えるか）
#   4 つ目の欄「|type=N」は、その変異がパターン N だけに効くことを示す（パターン N の case の中、または N だけが使う値。mutations_led.txt。
#   tools/verify_all.sh が、変更した既存パターン（changed_patterns.txt）の変異を除くのに使う。mutate.sh 自体は無視する）
# 結果:
#   MISMATCH  … 検出できた（期待どおり）。追加パターンのテスト（RUNNER=run_pattern_<名前>.sh）では FAIL
#   ALL MATCH … 検出できなかった（その箇所が実行されていない／結果が変わらない変異／テスト不足）。追加パターンのテストでは PASS
#               パターンを追加した後に既存の変異がこうなったら、「何個目」が追加したコードの方にずれていないか確かめる（AGENTS.md 4.7）
#   BROKEN    … 変異でコンパイルできなかった・異常終了した（検出力の判定には使えない）
#   SKIP      … 置換前の文字列が見つからない
D="$(cd "$(dirname "$0")" && pwd)"; A="$1"; B="$2"
S="$D/work_mut"
while IFS= read -r mut; do
  [ -z "$mut" ] && continue
  rm -rf "$S"; mkdir -p "$S"; cp "$B/main.c" "$B/l_lib.c" "$B/app.h" "$B/l_lib.h" "$S/"
  python -I - "$S/main.c" "$mut" <<'PY' || { echo "SKIP           $mut"; continue; }
import sys
p = sys.argv[1]; a, b, n = sys.argv[2].split('|')[:3]
raw = open(p, 'rb').read()
try:
    t = raw.decode('utf-8'); enc = 'utf-8'
except UnicodeDecodeError:
    t = raw.decode('cp932'); enc = 'cp932'
i = -1
for _ in range(int(n)):
    i = t.index(a, i + 1)
t = t[:i] + b + t[i + len(a):]
open(p, 'wb').write(t.encode(enc))
PY
  out=$(bash "$D/${RUNNER:-run.sh}" "$A" "$S" 300000 1 2 2>&1)
  if echo "$out" | grep -q "異常終了\|error:"; then r="BROKEN"
  else r=$(echo "$out" | tail -1); r="${r#RESULT: }"; fi
  printf '%-14s %s\n' "$r" "$mut"
done
rm -rf "$S"
