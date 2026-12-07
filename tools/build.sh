#!/usr/bin/env bash
# 使い方: build.sh <ソースフォルダ> [pa|nopa]
#   pa   : 評価期間中と同じ（procedural abstraction 有効, 既定）
#   nopa : 評価期限後と同じ（-Opa-）
# 結果: <ソースフォルダ>/out_<mode>/LEDCtrl.hex と、サイズ判定を表示
set -u
SRC="$(cd "$1" && pwd)"; MODE="${2:-pa}"
OUT="$SRC/out_$MODE"; rm -rf "$OUT"; mkdir -p "$OUT"
OPT=""; [ "$MODE" = "nopa" ] && OPT="-Opa-"
# MPLAB C18 の場所は tools/env.sh が探す（C:\MCC18、インストーラーの既定の Program Files の下、PATH、環境変数 C18_DIR）
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/env.sh"
[ -n "$C18_DIR" ] || { echo "MPLAB C18 not found (powershell -File tools/doctor.ps1 で確認)"; exit 1; }
CC="$C18_DIR/bin/mcc18.exe"; LINK="$C18_DIR/bin/mplink.exe"; C18W="$(cygpath -w "$C18_DIR")"
cd "$SRC"
fail=0
for f in usb_descriptors.c main.c 'Microchip\USB\usb_device.c' 'Microchip\USB\HID Device Driver\usb_function_hid.c' eeprom.c l_lib.c; do
  o="$OUT/$(basename "${f//\//}" .c).o"
  msg=$("$CC" -p=18F14K50 $OPT -I=".\Microchip\Include" -I="$C18W\h" "$f" -fo="$(cygpath -w "$o")" 2>&1 | grep -v "^MPLAB C18\|^Copyright\|Days remaining\|evaluation becomes\|^$")
  [ -n "$msg" ] && echo "$msg"
  [ -f "$o" ] || fail=1
done
[ $fail = 1 ] && { echo "COMPILE FAILED"; exit 1; }
cd "$OUT"
objs="usb_descriptors.o main.o usb_device.o usb_function_hid.o eeprom.o l_lib.o"
# 実機用リンク
MSYS_NO_PATHCONV=1 "$LINK" /p18F14K50 "$(cygpath -w "$SRC/rm18f14k50.lkr")" $objs "/l$C18W\lib" /oLEDCtrl.cof /MLEDCtrl.map /W > link.log 2>&1
if grep -q "Errors    : 0" link.log && [ -f LEDCtrl.hex ]; then FIT=OK; else FIT=NG; fi
# サイズ測定用リンク（領域を 0x7FFF まで広げる。実機には使わない）
sed 's/START=0x1000           END=0x3FFF/START=0x1000           END=0x7FFF/' "$SRC/rm18f14k50.lkr" > measure.lkr
MSYS_NO_PATHCONV=1 "$LINK" /p18F14K50 measure.lkr $objs "/l$C18W\lib" /oMeasure.cof /MMeasure.map /W > measure.log 2>&1
python -I - Measure.hex "$FIT" "$MODE" <<'PY'
import sys
base=0;hi=0;n_=0
for l in open(sys.argv[1]):
    l=l.strip()
    if not l.startswith(':'): continue
    n=int(l[1:3],16);a=int(l[3:7],16);t=int(l[7:9],16)
    if t==4: base=int(l[9:13],16)<<16
    elif t==0 and 0x1000<=base+a<0x200000:
        hi=max(hi,base+a+n); n_+=n
print(f"[{sys.argv[3]}] fit={sys.argv[2]}  app_bytes={n_}  end={hi:#06x}  margin={0x4000-hi:+d} bytes")
PY
# 測定用の hex は 0x3FFF を超えることがあり実機には使えないので消す（map はサイズ調査用に残す）
rm -f Measure.hex Measure.cof measure.lkr
