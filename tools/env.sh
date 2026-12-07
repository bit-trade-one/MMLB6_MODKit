# ツールが PATH に無くても、標準のインストール先にあれば使えるようにする（tools/verify_all.sh などから source する）
# winget などで入れた直後は、起動中のシェル（AI エージェントを含む）の PATH に反映されないため
_add_path() { [ -d "$1" ] || return 0; case ":$PATH:" in *":$1:"*) ;; *) PATH="$PATH:$1";; esac; }
_la="$(cygpath -u "${LOCALAPPDATA:-}" 2>/dev/null)"

# PC テスト用の C コンパイラ: LLVM-MinGW（winget の MartinStorsjo.LLVM-MinGW.UCRT）を最優先にする
#   C の実行時ライブラリを自前で持っているので、Visual Studio が無くてもビルドできる
#   winget はその bin をユーザーの PATH に足すが、起動中のシェルには反映されない。また Windows ではマシンの PATH
#   （C:\Program Files\LLVM\bin など。こちらの clang はリンクに Visual Studio が必要）が先に来るので、明示的に先頭に置く
#   zip を手で展開した場合は、LLVM_MINGW_DIR にその bin フォルダを指定する
_lm=""
if [ -n "${LLVM_MINGW_DIR:-}" ]; then
  _d="$(cygpath -u "$LLVM_MINGW_DIR" 2>/dev/null)"; [ -x "$_d/clang.exe" ] && _lm="$_d"
fi
if [ -z "$_lm" ]; then
  for _base in "$_la/Microsoft/WinGet/Packages" "/c/Program Files/WinGet/Packages"; do
    for _d in "$_base"/MartinStorsjo.LLVM-MinGW.UCRT_*/llvm-mingw-*-ucrt-x86_64/bin; do
      [ -x "$_d/clang.exe" ] && _lm="$_d"     # 版が複数あれば、名前順で最後（日付が新しいもの）
    done
  done
fi
[ -n "$_lm" ] && PATH="$_lm:$PATH"
# LLVM-MinGW が無いときは、公式の LLVM（Visual Studio がある PC 向け）
_add_path "/c/Program Files/LLVM/bin"
_add_path "/c/Program Files/Git/cmd"
if ! python -c "import sys" >/dev/null 2>&1; then
  # python.org / winget の Python は、ユーザーごとに %LOCALAPPDATA%\Programs\Python\Python3xx に入る
  for _d in "$_la"/Programs/Python/Python3* "/c/Program Files/Python3"*; do
    if [ -x "$_d/python.exe" ]; then PATH="$_d:$PATH"; break; fi
  done
fi
export PATH

# MPLAB C18 の場所（C18_DIR に、bin・h・lib があるフォルダを Git Bash の形 /c/... で入れる。見つからなければ空）
#   順番: 環境変数 C18_DIR で指定した場所 → C:\MCC18 → インストーラーの既定（Program Files の下）→ PATH 上の mcc18
_c18=""
if [ -n "${C18_DIR:-}" ]; then
  _d="$(cygpath -u "$C18_DIR" 2>/dev/null)"; [ -x "$_d/bin/mcc18.exe" ] && _c18="$_d"
fi
if [ -z "$_c18" ]; then
  for _d in /c/MCC18 "/c/Program Files (x86)/Microchip/mplabc18/v3.47" "/c/Program Files/Microchip/mplabc18/v3.47" \
            "/c/Program Files (x86)/Microchip/mplabc18"/v* "/c/Program Files/Microchip/mplabc18"/v*; do
    if [ -x "$_d/bin/mcc18.exe" ]; then _c18="$_d"; break; fi
  done
fi
if [ -z "$_c18" ] && _d="$(command -v mcc18 2>/dev/null)" && [ -n "$_d" ]; then _c18="$(dirname "$(dirname "$_d")")"; fi
C18_DIR="$_c18"; export C18_DIR
unset -f _add_path; unset _la _lm _d _base _c18
