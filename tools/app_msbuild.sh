# PC アプリのビルドに使う MSBuild を探す（tools/build_app.sh・tools/check_app_golden.sh から source する）
#   vs      … Visual Studio 2022（または Build Tools）の MSBuild。新しいコンパイラ（Roslyn）で、exe が毎回同じになる
#   builtin … Windows 標準の MSBuild 4.0（C:\Windows\Microsoft.NET\Framework\v4.0.30319）。追加のインストール不要
#             コンパイラは C# 5 まで（csproj に LangVersion 5 を指定済み。VS でも C# 6 以降の書き方はエラーになる）
#             .NET 4.8 の参照アセンブリ（Developer Pack）がないと警告 MSB3644 が出るが、ビルドはできる
# APP_MSBUILD=vs / builtin で選ぶ。未指定なら、vs があれば vs、なければ builtin
MSBUILD_BUILTIN=/c/Windows/Microsoft.NET/Framework/v4.0.30319/MSBuild.exe
MSBUILD_VS=""
_vswhere="/c/Program Files (x86)/Microsoft Visual Studio/Installer/vswhere.exe"
if [ -x "$_vswhere" ]; then
  _p=$("$_vswhere" -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' 2>/dev/null | head -1 | tr -d '\r')
  [ -n "$_p" ] && MSBUILD_VS="$(cygpath -u "$_p")"
fi
[ -z "$MSBUILD_VS" ] && [ -x "/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" ] \
  && MSBUILD_VS="/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe"
[ -n "$MSBUILD_VS" ] && [ ! -x "$MSBUILD_VS" ] && MSBUILD_VS=""

# app_msbuild_path <vs|builtin> → MSBuild のパス（見つからなければ空）
app_msbuild_path() {
  case "$1" in
    vs) echo "$MSBUILD_VS" ;;
    builtin) [ -x "$MSBUILD_BUILTIN" ] && echo "$MSBUILD_BUILTIN" ;;
  esac
}

# 使う MSBuild の種類（APP_MSBUILD の指定、または自動選択）
app_msbuild_kind() {
  case "${APP_MSBUILD:-}" in
    vs|builtin) echo "$APP_MSBUILD" ;;
    "") if [ -n "$MSBUILD_VS" ]; then echo vs; else echo builtin; fi ;;
    *) echo "APP_MSBUILD must be vs or builtin" >&2; return 1 ;;
  esac
}
