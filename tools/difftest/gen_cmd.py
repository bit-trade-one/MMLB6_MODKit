# 使い方: python gen_cmd.py <main.c> <出力.c>
# main.c から「変数定義」と「ProcessIO の USB コマンド処理部分」（と CMD_ で始まるヘルパー）を抜き出し、
# PC でコンパイルできる形にする（USB 関数・EEPROM 書き込み・Reset はハーネス側のスタブ）
import sys, re

def rd(p):
    b = open(p, 'rb').read()
    try:
        return b.decode('utf-8')
    except UnicodeDecodeError:
        return b.decode('cp932')

m = rd(sys.argv[1]).replace('\r\n', '\n')

var = m[m.index('/** VARIABLES'):m.index('/** VECTOR REMAPPING')]
var = '\n'.join(x for x in var.split('\n') if not x.strip().startswith('#pragma'))
var = re.sub(r'\brom\b', '', var)
var = re.sub(r'\bnear\b', '', var)

# バージョン文字列は意図して変えている（0.0.5 → 0.0.5c）ので、比較の前に同じ値にそろえる。
# 代わりに「文字列の長さ = VERSION_STR_LEN」をここで確認する（ずれると応答が壊れるため）
mv = re.search(r'#define VERSION_STR_LEN\s+(\d+)', var)
ms = re.search(r'c_version\[\]\s*=\s*"([^"]*)"', var)
assert mv and ms and int(mv.group(1)) == len(ms.group(1)), 'VERSION_STR_LEN と c_version の長さが合っていない'
var = re.sub(r'#define VERSION_STR_LEN\s+\d+', '#define VERSION_STR_LEN 5', var)
var = re.sub(r'c_version\[\]\s*=\s*"[^"]*"', 'c_version[]="0.0.5"', var)

s = m.index('    // User Application USB tasks')
e = m.index('\n}\n', s)
cmd = m[s:e]
# _asm ... _endasm（遅延用の bra 命令）は PC では意味がないので消す
cmd = re.sub(r'_asm.*?_endasm', '', cmd, flags=re.S)

funcs = []; protos = []
for mm in re.finditer(r'^(BYTE|WORD|void) (CMD_\w+)\(([^)]*)\)\n\{', m, re.M):
    fe = m.index('\n}\n', mm.start()) + 3
    funcs.append(m[mm.start():fe])
    protos.append('%s %s(%s);' % (mm.group(1), mm.group(2), mm.group(3)))

out = ('#include "app.h"\n' + '\n'.join(protos) + '\n' + var +
       '\nvoid ProcessIO_USB(void)\n{\n\tBYTE fi, fj, b_tmp;\n\tchar tmp;\n' + cmd + '\n}\n' + '\n'.join(funcs))
open(sys.argv[2], 'w', encoding='utf-8').write(out)
