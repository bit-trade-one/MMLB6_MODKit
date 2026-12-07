#!/usr/bin/env bash
# ファーム・アプリを変更した後の確認を、まとめて行う。最後の行が VERIFY: PASS / VERIFY: FAIL
# 使い方: bash tools/verify_all.sh [--quick]
#   --quick  … 変異テスト（テスト自体の検出力の確認。時間がかかる）を省く。作業の途中用。完成時は必ず --quick なしで実行する
# 確認すること:
#   1. ツール（python, clang, C18）  2. 文字コード（ファームは ASCII のみ）  3. ファームのビルド（nopa。プログラム領域に収まるか）
#   4. 既存の処理が基準（tools/difftest/baseline = 公開時点のファーム 0.0.5c。変更しない）と同じか
#      （LED 処理・USB コマンド・起動時の EEPROM 読み込みの差分テスト）
#      基準の OUTPUT_TYPE_MAX（7）は firmware/app.h の値に読み替えて比べる（追加パターンを受け付けること以外の違いを探す）
#      わざと変更した既存パターン（tools/difftest/changed_patterns.txt。AGENTS.md 6.8）は、LED 処理の比較から外す
#   5. 追加・変更したパターンのテスト（tools/difftest/run_pattern_*.sh。追加・変更したパターンの数だけ必要）
#   6. 頑丈さのテスト（run_robust.sh）: 追加・変更したパターンに、9 バイトすべてでたらめな値を入れても、
#      出力が 0〜100 に収まり、範囲外アクセス・0 での割り算・無限ループがないか
#   7. 変異テスト: わざとバグを入れて、すべてのテストが検出できるか（既存 LED・コマンド・EEPROM 読み込み、追加パターンごと）
#      既存の変異が検出されない時は、変異リストの「何個目」が追加したコードの方にずれていることが多い（AGENTS.md）
#      変更した既存パターンだけに効く変異（mutations_led.txt の「|type=N」）は除く
#   8. 設定アプリのビルド（Windows 標準のコンパイラ = C# 5 の範囲か）
#   参考: ファームの hex が基準（firmware/golden）と同じか（動作を変えたら違うのが正しい。表示だけ）
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"; cd "$ROOT"
. "$ROOT/tools/env.sh"
QUICK=0; [ "${1:-}" = "--quick" ] && QUICK=1
REF=tools/difftest/baseline
LOG="$ROOT/tools/difftest/work_verify"; rm -rf "$LOG"; mkdir -p "$LOG"
T0=$(date +%s)
NG=0; SUMMARY=""
ok()  { SUMMARY="$SUMMARY  OK  $1"$'\n'; echo "   OK  $1"; }
ng()  { SUMMARY="$SUMMARY  NG  $1"$'\n'; echo "   NG  $1"; NG=$((NG+1)); }
info(){ SUMMARY="$SUMMARY  --  $1"$'\n'; echo "   --  $1"; }
# run <名前> <合格時に最後の行に含まれる文字列> <コマンド...>
run() {
  local name="$1" want="$2"; shift 2
  local log="$LOG/$name.log"
  "$@" > "$log" 2>&1; local e=$?
  local last; last=$(grep -v '^\s*$' "$log" | tail -1)
  if [ $e = 0 ] && echo "$last" | grep -q "$want"; then ok "$name: $last"
  else ng "$name: $last  (log: tools/difftest/work_verify/$name.log)"; grep -v '^\s*$' "$log" | tail -8 | sed 's/^/        /'; fi
}

echo "== 1. tools"
for c in python clang; do command -v $c >/dev/null 2>&1 && ok "$c: $(command -v $c)" || ng "$c not found (powershell -File tools/doctor.ps1 で確認)"; done
[ -n "$C18_DIR" ] && ok "C18: $("$C18_DIR/bin/mcc18.exe" -v 2>&1 | grep -m1 'MPLAB C18') ($(cygpath -w "$C18_DIR"))" || ng "C18 not found (powershell -File tools/doctor.ps1 で確認)"

echo "== 2. encoding"
run encoding "ENCODING: OK" python -I tools/check_encoding.py

echo "== 3. firmware build (nopa)"
run build_nopa "fit=OK" bash tools/build.sh firmware nopa
if [ -f firmware/golden/LEDCtrl_nopa.hex ] && [ -f firmware/out_nopa/LEDCtrl.hex ]; then
  cmp -s firmware/out_nopa/LEDCtrl.hex firmware/golden/LEDCtrl_nopa.hex \
    && info "firmware hex = firmware/golden (behavior unchanged)" \
    || info "firmware hex != firmware/golden (expected if behavior changed; update golden only after the hardware check)"
fi

MAX=$(sed -n -E 's/^#define OUTPUT_TYPE_MAX[[:space:]]+([0-9]+).*/\1/p' firmware/app.h)
REFMAX=$(sed -n -E 's/^#define OUTPUT_TYPE_MAX[[:space:]]+([0-9]+).*/\1/p' $REF/app.h)
# わざと変更した既存パターン: tools/difftest/changed_patterns.txt の各行「番号  理由」（# から行末はコメント）
CHANGED=""
if [ -f tools/difftest/changed_patterns.txt ]; then
  CHANGED=$(sed -e 's/#.*//' tools/difftest/changed_patterns.txt | tr -d '\r' | awk 'NF{print $1}' | sort -n -u | tr '\n' ' ' | sed 's/ $//')
fi
for c in $CHANGED; do
  case "$c" in [1-9]|[1-9][0-9]) [ "$c" -le "$REFMAX" ] && continue;; esac
  ng "changed_patterns.txt: '$c' is not an existing pattern number (1-$REFMAX)"; CHANGED=""; break
done
NCHANGED=$(echo "$CHANGED" | wc -w)
echo "== 4. existing logic vs baseline 0.0.5c (OUTPUT_TYPE_MAX: firmware $MAX, baseline $REFMAX -> compared as $MAX)"
[ -n "$CHANGED" ] && info "changed existing patterns, not compared with the baseline: $CHANGED (tools/difftest/changed_patterns.txt)"
run diff_led  "ALL MATCH" env EXCLUDE_TYPES="$CHANGED" bash tools/difftest/run.sh $REF firmware 1000000 1 2 3
run diff_cmd  "ALL MATCH" env A_OUTPUT_TYPE_MAX=$MAX bash tools/difftest/run_cmd.sh $REF firmware 300000 1 2 3
run diff_init "ALL MATCH" env A_OUTPUT_TYPE_MAX=$MAX bash tools/difftest/run_init.sh $REF firmware 200000 1 2 3

echo "== 5. added / changed pattern tests"
PATTERNS=$(ls tools/difftest/run_pattern_*.sh 2>/dev/null | sed -E 's#.*/run_pattern_(.*)\.sh#\1#')
NADDED=$((MAX - REFMAX)); NTESTS=$(echo "$PATTERNS" | grep -c . ); NNEED=$((NADDED + NCHANGED))
ADDED=""; [ "$NADDED" -gt 0 ] && ADDED=$(seq $((REFMAX+1)) $MAX | tr '\n' ' ' | sed 's/ $//')
if [ "$NNEED" -le 0 ]; then ok "pattern tests: no added or changed patterns (types 0-$MAX are the official ones)"
elif [ "$NTESTS" -ge "$NNEED" ]; then ok "pattern tests: $NTESTS for $NNEED added/changed pattern(s) (added: ${ADDED:-none}; changed: ${CHANGED:-none})"
else ng "pattern tests: only $NTESTS for $NNEED added/changed pattern(s); add tools/difftest/run_pattern_<name>.sh for each (templates: tools/difftest/templates/)"; fi
for p in $PATTERNS; do run "pattern_$p" "RESULT: PASS" bash tools/difftest/run_pattern_$p.sh firmware 3000 1 2 3; done

echo "== 6. robustness (any settings bytes) of added / changed patterns"
TARGETS=$(echo "$ADDED $CHANGED" | xargs)
if [ -z "$TARGETS" ]; then ok "robustness: no added or changed patterns"
elif [ $QUICK = 1 ]; then run robust "RESULT: PASS" bash tools/difftest/run_robust.sh firmware "$TARGETS" 100 1
else run robust "RESULT: PASS" bash tools/difftest/run_robust.sh firmware "$TARGETS" 300 1 2 3; fi

if [ $QUICK = 1 ]; then
  echo "== 7. mutation tests: skipped (--quick)"; info "mutation tests skipped (--quick)"
else
  echo "== 7. mutation tests (every mutation must be detected)"
  mut() {  # mut <名前> <runner> <変異リスト>
    local name="$1" runner="$2" list="$3" use="$LOG/mut_$1.list" skipped=0 c n
    if [ ! -s "$list" ]; then ng "mut_$name: $list is missing or empty"; return; fi
    tr -d '\r' < "$list" > "$use"
    for c in $CHANGED; do   # 変更した既存パターンだけに効く変異（|type=N）は除く
      n=$(grep -c -E "\|type=$c$" "$use"); skipped=$((skipped + n))
      grep -v -E "\|type=$c$" "$use" > "$use.tmp"; mv "$use.tmp" "$use"
    done
    env A_OUTPUT_TYPE_MAX=$MAX EXCLUDE_TYPES="$CHANGED" RUNNER=$runner bash tools/difftest/mutate.sh $REF firmware < "$use" > "$LOG/mut_$name.log" 2>&1
    local total det bad
    total=$(grep -c . "$LOG/mut_$name.log"); det=$(grep -cE '^(MISMATCH|FAIL) ' "$LOG/mut_$name.log")
    [ $skipped -gt 0 ] && info "mut_$name: $skipped mutation(s) inside changed patterns ($CHANGED) skipped"
    if [ "$total" -gt 0 ] && [ "$det" = "$total" ]; then ok "mut_$name: $det/$total detected"
    else ng "mut_$name: $det/$total detected (log: tools/difftest/work_verify/mut_$name.log)"
      grep -vE '^(MISMATCH|FAIL) ' "$LOG/mut_$name.log" | head -8 | sed 's/^/        /'; fi
  }
  mut led  run.sh      tools/difftest/mutations_led.txt
  mut cmd  run_cmd.sh  tools/difftest/mutations_cmd.txt
  mut init run_init.sh tools/difftest/mutations_init.txt
  for p in $PATTERNS; do mut "pattern_$p" run_pattern_$p.sh tools/difftest/mutations_pattern_$p.txt; done
fi

echo "== 8. app build (Windows built-in compiler, C# 5)"
. tools/app_msbuild.sh
MSB=$(app_msbuild_path builtin)
if [ -z "$MSB" ]; then ng "app build: built-in MSBuild not found (.NET Framework 4.x)"
else
  OUT="$LOG/app"; WOUT="$(cygpath -w "$OUT")"
  (cd app && MSYS_NO_PATHCONV=1 "$MSB" MMLB6_ConfigTool.csproj /p:Configuration=Release /p:Platform=x86 \
     "/p:OutDir=$WOUT\\out\\" "/p:BaseIntermediateOutputPath=$WOUT\\obj\\" /t:Rebuild /nologo /v:minimal 2>&1 \
     | iconv -c -f CP932 -t UTF-8) > "$LOG/app_build.log"
  if [ -f "$OUT/out/LED_Controller_for_Models_CT.exe" ]; then ok "app build (C# 5): OK"
  else ng "app build failed (log: tools/difftest/work_verify/app_build.log)"; grep -E "error" "$LOG/app_build.log" | head -8 | sed 's/^/        /'; fi
fi

echo
echo "== summary ($(( $(date +%s) - T0 )) s)"
printf '%s' "$SUMMARY"
[ $NG = 0 ] && echo "VERIFY: PASS" || { echo "VERIFY: FAIL ($NG)"; exit 1; }
