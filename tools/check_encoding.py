# リポジトリのテキストファイルが UTF-8 になっているか確認する（Shift_JIS などが紛れ込んでいないか）
#   C / ヘッダ / リンカスクリプト … UTF-8（BOM なし）。C18 で問題なくビルドできることを確認済み
#   firmware/ の C / ヘッダ / リンカスクリプト … ASCII のみ（コメントは英語。MPLAB IDE 8 のエディタで化けないように）
#   C# … UTF-8（BOM あり）。Visual Studio の標準
#   その他のテキスト … UTF-8（BOM の有無は問わない）
# 使い方: python -I tools/check_encoding.py      （git で管理しているファイルを調べる）
# MPLAB IDE 8 のエディタは Shift_JIS 前提なので、そこで日本語を書いて保存すると引っかかる
import subprocess, sys, os, re

BINARY = ('.png', '.ico', '.pdf', '.exe', '.hex', '.mcw', '.zip')
root = subprocess.run(['git', 'rev-parse', '--show-toplevel'], capture_output=True, check=True).stdout.decode('utf-8').strip()   # パスに日本語があっても読めるように UTF-8 で読む
files = subprocess.run(['git', '-c', 'core.quotepath=false', 'ls-files', '-z'], cwd=root,
                       capture_output=True, check=True).stdout.decode('utf-8').split('\0')
bad = []
for f in files:
    if not f or f.lower().endswith(BINARY):
        continue
    if not os.path.isfile(os.path.join(root, f)):
        continue    # git で管理しているが作業フォルダで削除・移動中のファイル（git status で分かるので、ここでは調べない）
    b = open(os.path.join(root, f), 'rb').read()
    has_bom = b.startswith(b'\xef\xbb\xbf')
    try:
        b.decode('utf-8')
    except UnicodeDecodeError as e:
        bad.append((f, 'UTF-8 ではない（Shift_JIS など）: %s' % e)); continue
    ext = os.path.splitext(f)[1].lower()
    if f.startswith('firmware/') and ext in ('.c', '.h', '.lkr') and any(c >= 0x80 for c in b):
        bad.append((f, 'firmware のソースに ASCII 以外の文字がある（MPLAB IDE 8 で文字化けする。コメントは英語で書く）'))
    if ext in ('.c', '.h', '.lkr') and has_bom:
        bad.append((f, 'C 系のファイルに BOM がある（C18 用は BOM なしにする）'))
    # app/ の文字化けの名残（変換できなかった文字 U+FFFD、半角カタカナ）。2026-12-03 にライセンス文の化けを直した
    if f.startswith('app/') and re.search('[�｡-ﾟ]', b.decode('utf-8')):
        bad.append((f, '文字化けらしい文字（U+FFFD・半角カタカナ）がある'))
    if ext == '.cs' and not has_bom and any(c >= 0x80 for c in b):
        bad.append((f, 'C# のファイルに BOM がない（日本語を含む場合は BOM ありにする）'))
sys.stdout.reconfigure(encoding='utf-8')
for f, why in bad:
    print('NG', f, '-', why)
print('ENCODING: OK' if not bad else 'ENCODING: NG (%d files)' % len(bad))
sys.exit(1 if bad else 0)
