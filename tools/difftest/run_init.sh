#!/usr/bin/env bash
# UserInit の EEPROM 読み込み部分の差分テスト
# 「// EEPROM」の行から「eeprom_data_sw = uc_temp;」までを抜き出し、ランダムな EEPROM 内容で
# 読み込み後の eeprom_data / eeprom_data_sw と、ReadEEPROM の呼び出し順を比べる
# 使い方: run_init.sh <元フォルダ> <変更後フォルダ> [回数] [シード...]
D="$(cd "$(dirname "$0")" && pwd)"; A="$1"; B="$2"; N="${3:-200000}"; shift 3 || true; SEEDS="${@:-1 2 3}"
W="$D/work_init"; rm -rf "$W"; mkdir -p "$W"
for v in A B; do
  src=$([ $v = A ] && echo "$A" || echo "$B")
  python -I - "$src/main.c" "$W/gen_$v.c" <<'PY' || exit 1
import sys
b = open(sys.argv[1], 'rb').read()
try: m = b.decode('utf-8')
except UnicodeDecodeError: m = b.decode('cp932')
m = m.replace('\r\n', '\n')
s = m.index('\t// EEPROM\n')
e = m.index('\teeprom_data_sw = uc_temp;\n', s) + len('\teeprom_data_sw = uc_temp;\n')
open(sys.argv[2], 'w', encoding='utf-8').write('void init_eeprom_part(void)\n{\n\tBYTE fi,fj;\n\tBYTE uc_temp = 0;\n' + m[s:e] + '}\n')
PY
  cp "$src/app.h" "$W/app.h"; cp "$D/GenericTypeDefs.h" "$W/"
  # A_OUTPUT_TYPE_MAX=8: 元（A）の出力タイプの上限を読み替える（パターンを追加した版と、追加分以外が同じかを比べる）
  if [ $v = A ] && [ -n "${A_OUTPUT_TYPE_MAX:-}" ]; then
    sed -i -E "s/^(#define OUTPUT_TYPE_MAX[[:space:]]+)[0-9]+/\1$A_OUTPUT_TYPE_MAX/" "$W/app.h"
    grep -qE "^#define OUTPUT_TYPE_MAX[[:space:]]+$A_OUTPUT_TYPE_MAX\b" "$W/app.h" || { echo "A_OUTPUT_TYPE_MAX: replace failed"; exit 1; }
  fi
  cat > "$W/h_$v.c" <<EOF
#include <stdio.h>
#include <stdlib.h>
#include "GenericTypeDefs.h"
#include "app.h"
BYTE eeprom_data[OUTPUT_NUM][EEPROM_DATA_SIZE]; BYTE eeprom_data_sw; BYTE rom_img[256];
static unsigned long long h = 1469598103934665603ULL;
static void hb(const void*p,int n){ const unsigned char*c=p; while(n--){ h^=*c++; h*=1099511628211ULL; } }
unsigned char ReadEEPROM(int adr){ hb(&adr, sizeof adr); return rom_img[adr & 0xFF]; }
#include "gen_$v.c"
static unsigned long long rs; static unsigned rnd(void){ rs = rs*6364136223846793005ULL + 1442695040888963407ULL; return (unsigned)(rs>>33); }
int main(int argc,char**argv){ long n = atol(argv[2]), i; int k; rs = strtoull(argv[1],0,10);
  for(i=0;i<n;i++){ for(k=0;k<256;k++){ rom_img[k] = (rnd()%3) ? rnd()%10 : rnd(); }
    for(k=0;k<OUTPUT_NUM*EEPROM_DATA_SIZE;k++) ((BYTE*)eeprom_data)[k] = rnd();
    eeprom_data_sw = rnd(); init_eeprom_part(); hb(eeprom_data, sizeof eeprom_data); hb(&eeprom_data_sw, 1); }
  printf("final %016llx\n", h); return 0; }
EOF
  clang -O1 -w -I"$W" "$W/h_$v.c" -o "$W/t_$v.exe" || exit 1
done
ok=1
for s in $SEEDS; do
  ra=$("$W/t_A.exe" $s $N | tail -1); rb=$("$W/t_B.exe" $s $N | tail -1)
  if [ "${ra#final }" = "$ra" ] || [ "${rb#final }" = "$rb" ]; then echo "seed $s: 異常終了"; ok=0; continue; fi
  if [ "$ra" = "$rb" ]; then echo "seed $s: 一致 ($ra)"; else echo "seed $s: 不一致"; ok=0; fi
done
[ $ok = 1 ] && echo "RESULT: ALL MATCH" || echo "RESULT: MISMATCH"
