# Windows 標準の C# コンパイラ（C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe, C# 5）で作った exe の
# 「ビルドするたびに変わる部分」を 0 にしてから SHA-256 を出す。python -I tools/modkit.py golden app から使う
#   変わる部分（2026-12-03 に 2 回ビルドして比べて確認）:
#     - PE ヘッダのビルド時刻（COFF TimeDateStamp）
#     - メタデータの #GUID ヒープ（モジュールの ID = MVID）
#     - #Strings ヒープの "<PrivateImplementationDetails>{GUID}"（MVID と同じ GUID が文字列で入る）
#   デバッグ情報（pdb のパスなど）が入っているとエラーにする（DebugType=none でビルドすること）
# 使い方: python -I tools/app_normalize.py <exe>   → 1 行目に SHA-256 を出す
import hashlib, re, struct, sys

b = bytearray(open(sys.argv[1], 'rb').read())
pe = struct.unpack_from('<I', b, 0x3C)[0]
assert b[pe:pe + 4] == b'PE\0\0', 'not a PE file'
nsect = struct.unpack_from('<H', b, pe + 6)[0]
optsize = struct.unpack_from('<H', b, pe + 20)[0]
opt = pe + 24
assert struct.unpack_from('<H', b, opt)[0] == 0x10B, 'expected PE32 (x86)'
struct.pack_into('<I', b, pe + 8, 0)        # TimeDateStamp
struct.pack_into('<I', b, opt + 64, 0)      # CheckSum（通常 0。念のため）

sects = []
for i in range(nsect):
    s = opt + optsize + 40 * i
    vsize, va, rawsize, rawptr = struct.unpack_from('<IIII', b, s + 8)
    sects.append((va, max(vsize, rawsize), rawptr))

def off(rva):
    for va, size, raw in sects:
        if va <= rva < va + size:
            return rva - va + raw
    raise ValueError('RVA %x not in any section' % rva)

def datadir(i):
    return struct.unpack_from('<II', b, opt + 96 + 8 * i)

dbg_rva, dbg_size = datadir(6)
if dbg_size:
    sys.exit('debug directory present: build with /p:DebugType=none /p:DebugSymbols=false')

cli_rva, _ = datadir(14)
cli = off(cli_rva)
md_rva, _ = struct.unpack_from('<II', b, cli + 8)
md = off(md_rva)
assert b[md:md + 4] == b'BSJB', 'metadata signature not found'
vlen = struct.unpack_from('<I', b, md + 12)[0]
p = md + 16 + vlen + 2
nstreams = struct.unpack_from('<H', b, p)[0]; p += 2
streams = {}
for _ in range(nstreams):
    so, ss = struct.unpack_from('<II', b, p); p += 8
    e = b.index(b'\0', p); name = b[p:e].decode('ascii'); p += (e - p + 4) & ~3
    streams[name] = (md + so, ss)

g, gs = streams['#GUID']
b[g:g + gs] = bytes(gs)
s, ss = streams['#Strings']
heap = bytes(b[s:s + ss])
pat = re.compile(rb'<PrivateImplementationDetails>\{[0-9A-Fa-f-]{36}\}')
heap = pat.sub(lambda m: b'<PrivateImplementationDetails>{' + b'0' * 36 + b'}', heap)
b[s:s + ss] = heap

print(hashlib.sha256(b).hexdigest())
