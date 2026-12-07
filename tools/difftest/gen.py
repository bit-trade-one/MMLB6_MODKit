# 使い方: python gen.py <main.c> <l_lib.c> <出力.c>
# main.c から「変数定義」「ProcessIO の LED 処理部分」「LED_ で始まる関数」を、
# l_lib.c から Switch_Input を抜き出し、PC でコンパイルできる形にする
import sys, re

def rd(p):
    b = open(p, 'rb').read()
    try:
        return b.decode('utf-8')
    except UnicodeDecodeError:
        return b.decode('cp932')

m = rd(sys.argv[1]).replace('\r\n', '\n')
l = rd(sys.argv[2]).replace('\r\n', '\n')

var = m[m.index('/** VARIABLES'):m.index('/** VECTOR REMAPPING')]
var = '\n'.join(x for x in var.split('\n') if not x.strip().startswith('#pragma'))
var = re.sub(r'\brom\b', '', var)
var = re.sub(r'\bnear\b', '', var)

pio = m[m.index('void ProcessIO(void)\n{'):m.index('    // User Application USB tasks')] + '\n}\n'

# LED_ で始まる関数（LED_duty_cal とヘルパー）（ProcessIO の LED 処理から呼ばれるもの）を抜き出す
funcs = []; protos = []
for mm in re.finditer(r'^(BYTE|WORD|void) (LED_\w+)\(([^)]*)\)\n\{', m, re.M):
    e = m.index('\n}\n', mm.start()) + 3
    funcs.append(re.sub(r'\brom\b', '', m[mm.start():e]))
    protos.append('%s %s(%s);' % (mm.group(1), mm.group(2), mm.group(3)))
assert any('LED_duty_cal' in p for p in protos)

ls = l.index('void Switch_Input(void)')
le = l.index('\n}\n', ls) + 3	# 関数末尾（行頭の } ）まで
sw = ('BYTE sw_now_fix=0;\nBYTE sw_now_fix_pre=0;\nBYTE sw_press_on_cnt=0;\nBYTE sw_press_off_cnt=0;\n'
      + l[ls:le])

head = ('#include "app.h"\n#include "l_lib.h"\n'
        'extern BYTE TMR2;\nextern BYTE port_rc0;\n#undef INPUT1\n#define INPUT1 port_rc0\n'
        + '\n'.join(protos) + '\n')
out = head + var + '\n' + sw + '\n' + pio + '\n#undef fi\n#undef fj\n' + '\n'.join(funcs)
open(sys.argv[3], 'w', encoding='utf-8').write(out)
