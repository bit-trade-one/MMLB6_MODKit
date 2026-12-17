# AGENTS.md — AI エージェント向けの作業指示

このファイルは、Claude Code・Codex などの AI エージェントが、このリポジトリで作業するときに最初に読む指示書です。
利用者は「このリポジトリをもとに、模型電光に新しい発光パターンを追加して。パターンの詳細は…」のような依頼をします。
**この指示書に従い、できるだけ自動で進めてください。ただし、決まっていないことや判断に迷うことは、推測で進めずに利用者に聞いてください。**

利用者は開発の経験がなく、PICkit などの書き込み器も持っていない前提です。説明は専門用語を避け、日本語で簡潔にしてください。特に Git の用語（ブランチ、コミット、マージなど）は使わないでください（4.3）。

---

## 1. このリポジトリ

模型電光（MMLB6）は、6 出力の LED コントローラーです（PIC18F14K50、USB 接続）。このリポジトリには次のものが入っています。

| 場所 | 内容 |
|---|---|
| `firmware/` | ファームウェア（C、MPLAB C18 v3.47 でビルド）。公式 Ver005 をもとにしたカスタム版 |
| `app/` | PC の設定アプリ（C# / WinForms、.NET Framework 4.8、x86） |
| `flash/` | コマンドラインの書き込みツール `MMLB6_Flash`（USB の HID ブートローダー経由） |
| `webapp/MMLB6_index_webhid.html` | ブラウザ（Chrome）で動く設定ツール（WebHID 版）。インストール不要 |
| `official/` | 公式の配布物（変更しない）: 公式ファーム hex Ver005、公式の書き込みツール `MMLB_UpdateTool.exe`、回路図 PDF |
| `tools/` | ビルド・テスト・環境診断のスクリプト |
| `tools/difftest/baseline/` | 差分テストの基準（公開時点のファーム 0.0.5c のソースの固定コピー）。**変更しない** |
| `tools/difftest/templates/` | 追加パターンのテストのひな形 |

人向けの使い方（エージェントの入れ方、頼み方、困ったときの対処）は `README.md` にあります。利用者への説明は、README と食い違わないようにしてください。

### 手本にするもの
公開時点では、パターンは公式と同じ 0〜7 だけです（追加パターンはありません）。
- ファーム: `firmware/main.c` の `ProcessIO` の `switch (eeprom_data_cp[TYPE_INDEX])`。光り方が近い既存パターンの `case` を手本にする（例: 明滅 = `OUTPUT_TYPE_SLOW_BLINK`）
- アプリ: `app/Form1.cs` で、手本にした既存パターンの定数（例: `OUTPUT_TYPE_SLOW_BLINK`）を検索する（4 か所の `case` と定数）
- テスト: `tools/difftest/templates/` のひな形（4.5）

---

## 2. ゴール（完成の条件）

次のすべてを満たしたら完成です。
1. 利用者と合意した仕様どおりに、ファームと設定アプリに新しいパターンが追加されている
2. `python -I tools/modkit.py verify`（`--quick` なし）の最後の行が `VERIFY: PASS`
3. 実機に書き込み、利用者が光り方と設定アプリの表示を確認して OK を出した
4. 実機用の基準（`firmware/golden/LEDCtrl_nopa.hex`）と `app/golden` を更新し、README のパターン一覧と `docs/` に記録した
5. 作業の区切りごとに `main` にコミットしてある（4.3。**push はしない**）

---

## 3. 利用者に聞く・頼むタイミング（必ず守る）

| タイミング | 内容 |
|---|---|
| ツールを入れる前 | 何を入れるか一覧を見せて了承をもらう。winget でのインストールは、各ソフトのライセンスに同意することになると伝える。Windows の確認画面（UAC）が出たら「はい」を押してもらう |
| C18 が無いとき | ダウンロードとインストールは利用者にしてもらう（winget に無い。Microchip のサイトでの操作とライセンス同意が要る）。インストール先は既定のまま（`Program Files` の下）でも `C:\MCC18` でもよい（6.3） |
| 実装を始める前 | 仕様を提案して OK をもらう（4.2） |
| 書き込みの前 | 「LED が止まり、LED の設定はすべて消える」ことを伝えて了承をもらう。設定アプリを閉じてもらう |
| 書き込みの後 | USB ケーブルの抜き差しを頼む（このボードはソフトで再起動できない） |
| 実機の確認 | 光り方と設定アプリの表示を見てもらい、OK をもらう（4.9） |
| 困ったとき | テストが通らない理由がわからない、仕様の解釈に迷う、ボードが反応しないなど |

---

## 4. 手順

### 4.0 置き場所
リポジトリは、利用者の指定がなければ **`C:\work\<リポジトリ名>`** に置いてください（既定・推奨）。別の場所にするときは、次を推奨します。
- パスに空白を入れない
- パスに日本語を含めない
- OneDrive の管理下（同期されるフォルダ。「ドキュメント」「デスクトップ」が同期対象になっていることが多い）を避ける

このリポジトリのスクリプトは、空白や日本語を含むパスでも動くことを確認済みです。それでも推奨にしているのは、ほかのツールでのトラブル（MPLAB IDE 8 などの古いツールがパスを扱えない、コマンドを打つときに引用符を忘れる）を避けるためです。OneDrive は、同期中のファイルがロックされてビルドが失敗することがあります。利用者がこれに当てはまる場所を指定した場合は、理由を説明して `C:\work` を勧めてください。それでも利用者がその場所を選んだら、そのまま進めて構いません。

### 4.1 環境の確認と準備
1. PowerShell で `powershell -ExecutionPolicy Bypass -File tools\doctor.ps1` を実行する。何もインストールしない確認だけのスクリプトです。足りないものと、入れ方が表示されます
2. 足りないものがあれば、3 章のとおり了承をもらってから winget で入れる。C18 は利用者に頼む
3. もう一度 `doctor.ps1` を実行し、最後の行が `DOCTOR: OK` になることを確認する
4. ツールとリポジトリが正しく動くかを、`python -I tools/modkit.py verify --quick` で確認する（数十秒）。`VERIFY: PASS` になるはずです

- PowerShell でリポジトリのルートから実行する。Python 3.9 以上の標準ライブラリを使用し、外部パッケージの導入は不要。
- Python が PATH にないときは doctor.ps1 の Python command 欄に出たパスを使う。ツールの検索は診断とビルドで tools/lib/environment.py を共有する。
- PC テスト用の C コンパイラは **LLVM-MinGW**（`winget install --id MartinStorsjo.LLVM-MinGW.UCRT -e`。ユーザー単位で入り、UAC は出ない）。C の実行時ライブラリを自前で持っているので、Visual Studio は要らない。公式の LLVM（`LLVM.LLVM`）は、リンクに Visual Studio のライブラリを使うので、Visual Studio がある PC でしか動かない。`doctor.ps1` は、実際に小さなプログラムをビルドして確かめる

### 4.2 仕様を決める（利用者の OK をもらう）
**既存パターン（1〜7）は変えず、新しい番号のパターンとして追加するのが原則です（6.8）。**「明滅をこう変えたい」という依頼でも、まず「明滅をもとにした新しいパターン」として追加することを提案してください。

利用者の説明をもとに、次の項目を埋めた仕様を提案してください。
- パターン名（設定アプリに表示する名前。短く）
- 光り方（時間の流れに沿って。式で書けるなら式も）
- パターン番号: 使われている最大の番号の次（`firmware/app.h` の `OUTPUT_TYPE_MAX` + 1）
- 設定 9 バイトの使い方（6.1）。項目ごとの名前・範囲・単位・初期値
- 境界の扱い（0 や最大値のとき、項目同士の大小関係が逆のときなど）
- 設定アプリの入力欄の割り当て（6.4）
- 「繰り返し / 1 回」・初期遅延・スイッチ入力・点灯チェックボックスは、既存パターンと同じ扱いにするか
- **公式版と区別する表記（強く推奨。6.7）**: ファームのバージョン表記（設定アプリの「FW Version」に表示される）と、設定アプリのタイトル。WebHID 版にも追加する場合は、そのタイトルも
- WebHID 版（`webapp/`）にも追加するか（設定アプリだけでよいか）

利用者の説明があいまいな点は、選択肢を示して選んでもらってください。

### 4.3 作業の記録（Git）
Git は、利用者にとっては「いつでも戻れるセーブポイント」です。操作はすべてエージェントが行い、利用者に Git のことを判断させないでください。
- 最初の記録前に、作業フォルダで `git config --get user.name` と `git config --get user.email` を個別に確認する。値は画面やログに出さない。診断の `INFO Git identity` は未設定項目の案内で、作業を続けられる。
  - 終了コード 1 または空白だけの値は未設定として、**不足する項目だけ**、各 `git commit` と `git tag` のサブコマンド直前に次のオプションを付ける。設定済みの値や環境変数は変更しない。設定の読み取りエラーは未設定と区別して原因を確認する。
  - 名前が未設定なら `-c "user.name=MMLB6 MODKit User"`、メールが未設定なら `-c "user.email=modkit@example.invalid"`。両方未設定の例は `git -c "user.name=MMLB6 MODKit User" -c "user.email=modkit@example.invalid" commit -m "作業内容"`。両方設定済みなら通常どおり実行する。
  - 仮の情報はそのコマンドにだけ適用し、グローバル設定にもリポジトリ設定にも保存しない。記録の履歴には残るので、履歴を公開する場合はその旨を伝える。
  - 記録操作の終了コードを確認し、失敗したら原因を調べて再試行する。成功を確認できるまでは「記録しました」と伝えない。
- **ブランチは作らず、`main` に直接コミットする**。利用者に確認せず、区切りのよいところで自動でコミットする
  - 例: 実装して `python -I tools/modkit.py verify --quick` が通ったとき、実機で直す前と直した後、実機で OK が出て仕上げたとき（4.10）
  - コミットメッセージは、何をしたかを日本語で短く書く（例: 「ダブルフラッシュを追加（テスト PASS、実機確認前）」）
- **利用者に話すときは Git の用語を使わない**。次のように言い換える
  - コミットした → 「ここまでの作業を記録しました（いつでもこの状態に戻せます）」
  - タグを付けた → 「実機で確認できた版として記録しました」
  - リセット・リバート → 「前の状態に戻す」
  - clone → 「ダウンロード」
- 利用者に「前の状態に戻して」と頼まれたら、記録の一覧を日時と内容で示し、どの時点に戻すかを確認してから戻す。戻した状態は新しいコミットとして記録し、それまでの記録は消さない（`git reset --hard` や履歴の書き換えはしない）
- **push はしない**。`origin` は公式の公開用リポジトリで、利用者には書き込み権限もない。利用者が自分の GitHub などで公開したいと頼んだ場合は、送り先が利用者自身のリポジトリであることを確認してから行う

### 4.4 ファームウェアを変更する
- `firmware/app.h`: `#define OUTPUT_TYPE_<名前> <番号>` を追加し、`OUTPUT_TYPE_MAX` を新しい番号にする
- `firmware/main.c`: `ProcessIO` の LED 処理の `switch (eeprom_data_cp[TYPE_INDEX])` に `case` を追加する
- バージョン表記 `c_version`（`main.c`）を、公式版と区別できる表記にする（6.7）。ファイル先頭の変更履歴も更新する。文字数が変わるときは `VERSION_STR_LEN` も直す
- ビルド: `python -I tools/modkit.py build firmware nopa`。最後の行の `fit=OK` と `margin`（空き容量）を確認する。**実機に書くのは nopa**
- 書き方の制約は 6.2

### 4.5 新しいパターンのテストを作る
- `tools/difftest/templates/` のひな形をコピーして作る
  - `harness_pattern_TEMPLATE.c` → `tools/difftest/harness_pattern_<名前>.c`。`PATTERN_TYPE` を設定し、2 つの `TODO`（`random_settings()` = 設定のばらつかせ方、`expected_duty()` = 毎ステップの正しい出力）を仕様から埋める。点灯しないとき（初期遅延中、回数を終えたとき、チェックボックスを外したとき）が 0 になることは、ひな形がすでに確かめる
  - 既存パターンと関係があるなら `REF_TYPE` にそのパターンを設定する。チャンネル 1 で同じ設定のまま動かし、その出力（`out_ref`）を使って比べられる（例:「明滅と同じタイミングで、明るさだけ変える」パターンなら `REF_TYPE = OUTPUT_TYPE_SLOW_BLINK`）
  - 埋める前のひな形は、必ず `RESULT: FAIL` になる
- 頑丈さのテスト（`python -I tools/modkit.py test robust`）は、追加・変更したパターンに対して `python -I tools/modkit.py verify` が自動で実行する（作る必要はない）。9 バイトすべてにでたらめな値を入れて、出力が 0〜100 に収まり、配列の範囲外アクセス・0 での割り算・無限ループがないかを確かめる（6.8）。落ちたときは、最後に表示される設定（`last case: [TYPE,NUM,INIT_DELAY,BRIGHTNESS,VALUE1..VALUE5]` × 6 出力）を手がかりに、その値でも安全に動くようにファームを直す
- 決まり（`python -I tools/modkit.py verify` が自動で見つけて実行する）:
  - 単体実行は `python -I tools/modkit.py test pattern_<名前> --cases 3000 --seeds 1 2 3`、検出力の確認は `python -I tools/modkit.py mutate pattern_<名前>`。名前には英数字とアンダースコアを使う。
  - 最後の行に `RESULT: PASS` / `RESULT: FAIL` を出し、終了コードも 0 / 1 にする
- テストの考え方: 仕様を、毎ステップ（1 ms）確かめられる性質や式にする。ファームのコードを写すのではなく、仕様から独立に書く。既存パターンと関係があるなら、並べて動かして比べる（例:「ある項目が 0 なら既存パターンと完全に同じ」）。パターンの各段階（明るくなる途中、暗いまま、など）が実際に通っていることを、`cov_a` / `cov_b` などで数えて確かめる
- `tools/difftest/mutations_pattern_<名前>.txt` に、新しいコードにわざとバグを入れる変異を 5〜10 個書く（書式は `置換前|置換後|main.c の中で何個目か`）。すべて検出されること（`RESULT: FAIL` になること）
- `tools/difftest/gen.py` は `main.c` から、変数定義（`/** VARIABLES` 〜 `/** VECTOR REMAPPING`）、`ProcessIO` の LED 処理、`LED_` で始まる関数だけを取り出して PC でコンパイルする。**補助関数を追加するときは名前を `LED_` で始め、グローバル変数は VARIABLES の区画に置く**

### 4.6 設定アプリを変更する
`app/Form1.cs` を変更します（6.4）。あわせて、アプリのタイトルを公式版と区別できるものにします（6.7）。ビルドは `python -I tools/modkit.py build app`（`$env:APP_MSBUILD='builtin'` を設定すると Windows 標準のコンパイラ）。設定アプリを起動中だと exe を上書きできないので、閉じてもらう。

WebHID 版にも追加すると決めた場合は、`webapp/MMLB6_index_webhid.html` の `PATTERNS`（パターン名と入力欄）と、9 バイトへの詰め方・読み方（`case` で既存パターンごとに書かれている部分）に追加する。WebHID 版は自動テストの対象外なので、実機で設定アプリと同じ値が読み書きできるかを利用者に確かめてもらう。

### 4.7 まとめて確認する
- 作業中は `python -I tools/modkit.py verify --quick`（数十秒）
- 完成時は `python -I tools/modkit.py verify`（変異テスト込み。数分。バックグラウンドで実行するとよい）
- `VERIFY: FAIL` のときは、表示された項目とログ（`tools/difftest/work_verify/`）を見て直す
- **テストを通すために、既存のテスト・変異リスト・基準（`tools/difftest/baseline/`、`firmware/golden/`、`app/golden/`）を書き換えてはいけない**。例外は次の 1 つだけです
  - 既存の変異（`mutations_led.txt` など）が検出されなくなったときは、まず「何個目」のずれを疑う。変異リストは `main.c` の中で何個目に出てくる文字列かで場所を指すので、追加した `case` に同じ文字列（`LED_cycle_end();` など）があると、指す場所が新しいコード側にずれる。追加したコードより後ろにある出現を指している行だけ、番号を追加分ずらして元の場所を指すように直す。直した理由は記録に残す
  - `mutations_led.txt` の 4 つ目の欄 `|type=N` は、その変異がパターン N だけに効くこと（パターン N の `case` の中、パターン N だけが使う値の処理、または検出がパターン N に頼っている補助関数の中。例: `LED_duty_cal()` は明滅と回転灯が使うが、検出は明滅による）を示す。わざと変更した既存パターン（6.8 の `changed_patterns.txt`）の変異は、`python -I tools/modkit.py verify` が自動で除く。この欄を消したり、書き換えたりしない

### 4.8 実機に書き込む（3 章のとおり了承をもらってから）
1. 書き込みツールが無ければ `python -I tools/modkit.py build flash` でビルドする
2. `flash/bin/Release/MMLB6_Flash.exe status` で、ボードがつながっていることを確認する
3. `flash/bin/Release/MMLB6_Flash.exe write firmware/out_nopa/LEDCtrl.hex --no-wait`
   - 必要ならブートモードへの切り替え、消去、書き込み、0x1000〜0x3FFF 全体の照合まで自動で行う（数秒）
   - `RESULT: FAIL ... do NOT unplug` のときは、**USB を抜かずに**同じコマンドをやり直す
4. 利用者に USB の抜き差しを頼み、`flash/bin/Release/MMLB6_Flash.exe wait app --timeout 600` で起動とバージョンを確認する（待つ時間が長いので、バックグラウンドで実行するとよい）

### 4.9 実機で確認してもらう
新しくビルドした設定アプリ（`app/bin/x86/Release/LED_Controller_for_Models_CT.exe`）で、利用者に次を確認してもらう。
- FW Version が新しいバージョンになっていて、右下のロゴに重なっていない
- ウィンドウのタイトルが、公式版と区別できる表記になっている
- 新しいパターンを選ぶと、項目が全部、切れずに表示される
- 「設定」を押すと、設定リストに値が表示される
- 実機の LED が仕様どおりに光る。項目の最小値・最大値・境界も試す

直したい点があれば 4.2 に戻ります。

### 4.10 仕上げ
1. 基準を更新する: `Copy-Item firmware/out_nopa/LEDCtrl.hex firmware/golden/LEDCtrl_nopa.hex`、`python -I tools/modkit.py golden app --save`。そのあと `firmware/golden/README.txt` に実機用の確認結果を追記する。PA 版はビルドも基準の更新もしない
2. README の「発光パターン」の表に追加し、仕様・テスト・実機確認の結果を `docs/<パターン名の英語>.md` に記録する（`docs/` が無ければ作る）
3. `python -I tools/modkit.py verify` をもう一度実行して PASS を確認し、`main` にコミットしてタグ（例: `hw-verified-<バージョン>`）を付ける。利用者には「実機で確認できた版として記録しました」とだけ伝える（4.3）
4. 利用者に、できたもの（`firmware/out_nopa/LEDCtrl.hex`、`app/bin/x86/Release/LED_Controller_for_Models_CT.exe`）の場所と、互換性の注意（6.6）を伝える

---

## 5. 絶対にしてはいけないこと

- **0x1000 未満（ブートローダー領域）に書き込まない**。このブートローダーは書き込み先アドレスを確認しないので、書き込むとブートローダーが壊れ、PICkit がないと直せなくなる。書き込みは必ず `MMLB6_Flash.exe` で行う（0x1000〜0x3FFF だけを書き、範囲外のデータがある hex は書く前に拒否する）。ブートローダーと直接通信する独自のコードを書かない
- **ブートローダー入りの完全版 hex（`*full*.hex`）や、出どころのわからない hex を書き込まない**。書き込んでよいのは、このリポジトリでビルドした `firmware/out_nopa/LEDCtrl.hex`、`firmware/golden/LEDCtrl_nopa.hex`、`official/MMLB6_Ver005_20251110.hex` だけ
- **設定ビット（コンフィグ）を書き換えない**（間違えると USB が動かなくなる）
- **ファームに、フラッシュメモリ（プログラム領域）や設定ビットを書き換えるコードを入れない**。ブートローダーは自分の領域を守っておらず、ボード側の書き込み保護もかかっていないので、ファームのコードからはフラッシュの全領域が書けてしまう。バグ 1 つでブートローダーが消え、PICkit がないと直せなくなる。書き込みツールをどれだけ安全にしても、この経路は防げない。具体的には次を禁止する:
  - `tblwt` 系の命令（`_asm` 内の `tblwt` / `tblwtpostinc` など。テーブル書き込み）
  - `EECON1` の `EEPGD` ビット（bit7）や `CFGS` ビット（bit6）を 1 にした書き込み・消去（`EECON1bits.EEPGD = 1`、`EECON1bits.CFGS = 1`、`EECON1bits.FREE = 1`、`EECON1 = 0x84` / `0x94` / `0xC4` など 0x40 以上の値の代入）
  - C18 ライブラリのフラッシュ書き込み関数（`<flash.h>` の `WriteBlockFlash`・`WriteBytesFlash`・`WriteWordFlash`・`EraseFlash` など）。`#include <flash.h>` もしない
  - `firmware/eeprom.c` の `WriteEEPROM()` を、データ EEPROM 以外を書くように変えること（今は `EECON1 = 0x04` = データ EEPROM のみ）
  - 設定や状態を保存したいときは、既存の `WriteEEPROM()`（データ EEPROM 256 バイト）だけを使う。使用中の番地は 0x10〜0x45（出力 6 × 9 バイト）と 0x50（スイッチ）。それ以外の番地を使うときは、利用者に相談して README と `docs/` に記録する（EEPROM はファームを書き込むたびに消えることも伝える）
  - 読み出し（`tblrd`、`rom` 変数の参照）は問題ない
- **書き込みや照合が失敗した状態で、USB の抜き差しを頼まない**（壊れたファームが起動する）。まず `write` をやり直す
- `tools/difftest/baseline/` と `official/` を変更しない
- テストを通すために、テストの判定・既存の変異・基準を書き換えない（4.7 の例外を除く）
- 利用者の了承なしに、ソフトのインストール、書き込み、外部への公開をしない。push は 4.3 のとおり（`origin` には送らない）

---

## 6. 技術メモ

### 6.1 設定データ（EEPROM。1 出力 9 バイト × 6 出力）
| 位置 | 名前（`app.h`） | 既存パターンでの意味 |
|---|---|---|
| 0 | `TYPE_INDEX` | パターン番号（0 = 未設定 … `OUTPUT_TYPE_MAX`）。範囲外のときは起動時に 0 に直される |
| 1 | `NUM_INDEX` | 0 = 繰り返し、1 = 1 回（ファーム側は「回数」として扱う） |
| 2 | `INIT_DELAY_INDEX` | 初期遅延（秒、0〜60） |
| 3 | `BRIGHTNESS_INDEX` | 輝度の段階（1〜20）。ゆらぎでは「強さ」 |
| 4〜8 | `VALUE1_INDEX`〜`VALUE5_INDEX` | パターンごとに自由。時間は 2 バイト（下位, 上位）のミリ秒（例: 明滅は VALUE2:VALUE1 = 明減時間、VALUE4:VALUE3 = OFF 時間） |

- 出力 n の 9 バイトは EEPROM の `0x10 + n*9` から、スイッチ設定は `0x50`。並び方は変えない（公式アプリ・設定ファイルとの互換のため）
- **ファームを書き込むと EEPROM はすべて消える**（ブートローダーの消去コマンドの仕様）

### 6.2 ファームウェアの書き方の制約
- **ソースは ASCII のみ**（コメントも英語）。`python -I tools/check_encoding.py` で確認できる（`python -I tools/modkit.py verify` にも含まれる）
- **C18 は整数の自動拡張をしない**: `BYTE * BYTE` は 8 ビットのままあふれる。`(WORD)a * (WORD)b` のように明示的にキャストする
- **フラッシュ・設定ビットへの自己書き込みは禁止**（5 章）。保存が必要なら `WriteEEPROM()` だけを使う
- 明るさは `LED_DUTY_TABLE`（21 段階、`{0,1,2,3,4,5,6,8,10,12,15,18,22,26,31,36,42,50,65,80,100}`）。段階から duty（0〜100）へは `b_para1 = 段階; LED_duty_from_index()`
- 処理は 1 ms ごと。チャンネルの経過時間は `ch_time`（ms）。周期の終わりで `LED_cycle_end()`（回数を数えて `ch_time = 0`）
- よく使う補助関数: `LED_load_on_off_time()`（w_para1 = VALUE2:VALUE1、w_para2 = VALUE4:VALUE3）、`LED_duty_cal()`（暗→明→暗の三角波）
- 出力は `LED_Out_Duty[pio_fi]` に duty（0〜100）を入れる。チャンネルの設定は `eeprom_data_cp[]` にコピー済み
- 作業用の変数（`b_para1`, `b_para2`, `w_para1`, `w_para2`, `w_tmp1`, `w_tmp3`, `duty_max`, `duty_diff` など。アクセス RAM）は、ほかの `case` と共用。値を次の 1 ms に持ち越したいときは、チャンネルごとの変数（`ch_*`。`led_*[]` と対応）を使う
- 乱数は `TMR2` の値を使う（ゆらぎ・蛍光灯が手本）
- プログラムの空きは約 2 KB（nopa で `margin` を確認）。RAM も少ないので、配列を増やすときは慎重に
- 複数の出力を連動させるパターン（回転灯は 3 出力を 1 組で使う）は難しい。まずは 1 出力で完結する設計を提案する

### 6.3 C18 と評価版
- C18 の場所は、`tools/lib/environment.py` が自動で探す。順番は、環境変数 `C18_DIR` → `C:\MCC18` → インストーラーの既定（`C:\Program Files (x86)\Microchip\mplabc18\v3.47` など）→ PATH 上の `mcc18`。空白を含むパスでもビルドでき、できる hex は同じ。`doctor.ps1` は見つけた場所を表示する
- それ以外の場所に入れた場合は、ビルドスクリプトを書き換えずに、`bin`・`h`・`lib` があるフォルダを `C18_DIR` に指定する（例: `$env:C18_DIR='D:\tools\mcc18'` で設定してから `python -I tools/modkit.py verify`）
- 利用者が MPLAB IDE 8 でプロジェクト `firmware/LEDCtrl.mcp` を開く場合、その中のパス（`dir_inc`・`dir_lib`）は `C:\MCC18` のままになっている。C18 が別の場所にあれば、そこに書き換える（IDE の Project > Build Options > Project > Directories でも変えられる）。ビルドスクリプトは `.mcp` を使わないので、IDE を使わなければ変えなくてよい
- C18 v3.47 の評価版は、60 日を過ぎると procedural abstraction（PA）最適化が使えなくなる。このリポジトリは、最初から PA を使わない（nopa）hex を実機用としているので影響はない
- `python -I tools/modkit.py build firmware pa` は PA が利用できる場合だけの参考用。公開時の `LEDCtrl_pa.hex` は比較・更新・実機書き込みの対象外

### 6.4 設定アプリ（`app/Form1.cs`）
- **C# 5 の範囲で書く**（`$"..."`、`?.`、`nameof`、`=>` で書くメソッド本体などは使えない。csproj の `LangVersion` は 5）
- 追加する場所: パターン名の配列 `light_pattern_name` と `light_pattern_value`、定数（`OUTPUT_TYPE_NUM`、`OUTPUT_TYPE_MAX`、`OUTPUT_TYPE_<名前>`、項目名の文字列、初期値）、4 つの `switch` の `case`:
  1. 設定リストの表示（`str_assign` を組み立てる）
  2. 入力欄の表示（`my_output_setting_pattern_parameter_disp`）
  3. 書き込み（入力欄の値を 9 バイトに詰める）
  4. パターンを切り替えたときの初期値（`cmbbx_output_pattern_SelectedIndexChanged`）
- 使える入力欄（デザイナーで定義済み。表示位置はコードで `OUTPUT_PARA1`〜`OUTPUT_PARA5` に動かす。項目名ラベルは `lbl_para2`〜`lbl_para6`、繰り返しのチェックボックスとそのラベルは `chkbx_loop` / `lbl_para1`）

  | 入力欄 | 範囲 | 小数 |
  |---|---|---|
  | `num_setup_val_init_delay` | 0〜60 | なし |
  | `num_setup_val_brightness` | 1〜20 | なし |
  | `num_setup_val_brightness_off` | 0〜20 | なし |
  | `num_setup_val_on_time` / `num_setup_val_off_time` | 0.02〜30（0.02 刻み） | 2 桁（秒） |
  | `num_setup_val_strength` | 1〜5 | なし |
  | `num_setup_val_speed` | 1〜10 | なし |
  | `num_setup_val_frequency` | 1〜5 | なし |
  | `num_setup_val_number` | 1〜100 | なし |

  同じ入力欄を 1 つのパターンで 2 回は使えない。足りないときは、デザイナー（`Form1.Designer.cs`）に入力欄を追加する
- すべての `case` で、使わない入力欄・ラベルの `Visible` を `false` にする（既存の `case` を複製すると漏れにくい）

### 6.5 テストの全体像（`python -I tools/modkit.py verify` が実行するもの）
- 基準は `tools/difftest/baseline/`（公開時点のファーム 0.0.5c。公式 Ver005 から、デバッグ用コマンド 0x40 と未使用の変数を除いたもの。光り方と設定の読み書きは Ver005 と同じ）
- `python -I tools/modkit.py test led`: LED 処理を基準と比べる（パターン 0〜7 だけを乱数で選ぶので、追加パターンは比べない）。`tools/difftest/changed_patterns.txt` に書いた既存パターンは、比べない（その出力は「未設定」に置き換えて動かす。6.8）
- `python -I tools/modkit.py test cmd` / `python -I tools/modkit.py test init`: USB コマンド処理・起動時の EEPROM 読み込みを基準と比べる。基準の `OUTPUT_TYPE_MAX` を新しい値に読み替える（`python -I tools/modkit.py verify` が `app.h` から自動で設定する）
- `harness_pattern_*.c`: 追加・変更したパターンごとのテスト（ひな形は `tools/difftest/templates/`）
- `python -I tools/modkit.py test robust`: 追加・変更したパターンの頑丈さのテスト（どんな設定値でも致命的にならないか。6.8）
- `python -I tools/modkit.py mutate` + `mutations_*.txt`: テスト自体の検出力

### 6.6 互換性（利用者に伝えること）
- 設定ファイル（.dat）と EEPROM の並び方は公式と同じ
- 公式アプリでは、追加パターンは「未設定」と表示される（ボード上の設定は、その出力を書き換えるまで残る）。公式アプリでエクスポートすると、追加パターンの設定は失われる
- 新しいアプリで公式ファームに追加パターンを書くと、ファームが受け付けない（エラー表示なし）
- WebHID 版（`webapp/`）に追加しなかった場合、WebHID 版では追加パターンが正しく表示されない

### 6.7 公式版とカスタム版の区別（強く推奨）
改造したファーム・アプリは、見た目で公式版と区別できるようにしてください。公式版と同じ表記のままだと、ほかの人に配ったときや問い合わせのときに、公式版と取り違えられます。利用者が「そのままでよい」と言った場合も、取り違えのおそれを一度説明してください。仕様の提案（4.2）で、具体的な表記を案として出します。

| 対象 | 場所 | 例 |
|---|---|---|
| ファームのバージョン表記 | `firmware/main.c` の `c_version`（と `VERSION_STR_LEN`） | `0.0.5c` → `0.0.5c-u1`（利用者ごとの印を付ける） |
| 設定アプリのタイトル | `app/Form1.Designer.cs` の `this.Text`（実行時に末尾へバージョンが付く）。このキットの時点で `(MOD)` が入っている | `LED Controller for Models Configuration Tool (MOD: ○○) ver ` |
| 設定アプリの製品名 | `app/Properties/AssemblyInfo.cs` の `AssemblyTitle` / `AssemblyProduct` | タイトルと同じ表記にそろえる |
| WebHID 版のタイトル（追加した場合） | `webapp/MMLB6_index_webhid.html` の `<title>` と `<h1>` | 「（カスタム版: ○○）」を付ける |

- ファームのバージョン表記は **半角英数字と記号（`.` `-` `_`）だけ**にする。設定アプリは、返ってきた文字列をそのまま表示する。長すぎると右下のロゴに重なるので、**10 文字程度まで**を目安にし、実機確認（4.9）で表示を確かめる（USB の返信には 62 文字まで入る）
- 公式版のバージョン表記（`0.0.5` など、末尾に印のないもの）と同じ表記は使わない
- exe のファイル名（`LED_Controller_for_Models_CT.exe`、csproj の `AssemblyName`）は変えない。ビルドや確認のスクリプトがこの名前を前提にしている
- アプリのタイトルを変えると exe が変わるので、`app/golden` の更新（4.10）が必要になる

### 6.8 設定データの互換性と、既存パターンの変更（原則しない）
ボードの設定（EEPROM の 9 バイト × 6）は、公式アプリ・公式ファーム・設定ファイル（.dat）と共通です。利用者が公式アプリとカスタム版を混ぜて使っても困らないように、次の方針を守ってください。

**原則: 既存パターン（1〜7）の光り方と、9 バイトの意味は変えない。新しい光り方は、新しい番号のパターンとして追加する。**

新しい番号で追加した場合は、公式版と混ぜても壊れません。
- 公式アプリでは「未設定」と表示されるだけ（ボードの設定は、その出力を書き換えるまで残る）
- 公式ファームは、知らない番号を受け付けない（書き込みは無視、起動時に未設定に戻す）
- 既存パターン 1〜7 は、どの組み合わせでも同じ意味で読み書きされる

既存パターンの意味を変えると、エラー表示なしに食い違います。
- 公式アプリで設定した値が、カスタムファームでは別の光り方になる
- カスタムアプリで設定したボードに公式ファームを書き戻すと（設定ファイル経由も含む）、別の光り方になる

**利用者がどうしても既存パターンを変えたいと言った場合**は、上の食い違いを説明して了承をもらったうえで、次をすべて守ります。
1. 9 バイトの各位置の意味と単位は公式のまま（例: 明滅の VALUE2:VALUE1 は「明減時間 ms」のまま）。変えてよいのは、その値からの光り方の計算だけ
2. 公式アプリで入力できる範囲（6.4 の入力欄の範囲）のどの値でも、そのパターンらしく光る（公式アプリで間違えて書いても、極端な光り方にならない）
3. それ以外のどんな値（各バイト 0〜255。古い設定ファイルや、別のファームで書かれた設定でありうる）でも、致命的にならない
   - 固まらない。1 ms ごとの処理を長引かせない（USB の応答が止まり、設定アプリから見えなくなる）
   - 配列の範囲外を読み書きしない。0 で割らない
   - 出力（`LED_Out_Duty`）は 0〜100 に収める
   - 意味のない値は、消灯か、いちばん近い有効な値として扱う
4. 公式版との組み合わせでどう見えるかを利用者に説明し、README と `docs/` に記録する
5. テストは次のとおりにする（**基準・既存のテストの判定・変異リストの中身は書き換えない**。5 章）
   - `tools/difftest/changed_patterns.txt` を作り、変更したパターン番号と理由を 1 行ずつ書く（例: `2  点滅の点灯中の明るさを半分にした（利用者の依頼、2026-12-07）`。`#` から行末はコメント）。`python -I tools/modkit.py verify` は、そのパターンを基準との比較（`python -I tools/modkit.py test led`）から外し、そのパターンだけに効く変異（`mutations_led.txt` の `|type=N`）も除く。ほかのパターン・USB コマンド・起動時の読み込みは、これまでどおり基準と比べる
   - 変更したパターンにも、追加パターンと同じように `harness_pattern_<名前>.c` と変異リストを作る（4.5。変更後の仕様を確かめる）
   - 頑丈さのテスト（`python -I tools/modkit.py test robust`）は、変更したパターンにも自動で実行される（上の 3 を確かめる）
   - 複数のパターンで使う補助関数（`LED_duty_cal()` など）を変えると、そのパターン全部の光り方が変わる。変えたいときは、補助関数を複製して、変更するパターン専用の関数（名前は `LED_` で始める）を作る

新しく追加するパターンでも、2・3 は同じように守る（公式アプリで別のパターンを書いた後の値や、古い設定が残っていることがある）。3 は `python -I tools/modkit.py test robust` が自動で確かめる。EEPROM の並び方（6.1）は、どの場合も変えない。

頑丈さのテストについて知っておくこと:
- 対象は、追加・変更したパターンだけ。変更していない公式のパターンは対象外（基準と同じ動きであることを、差分テストで確かめている）
- 公式のパターンにも、設定アプリでは書けない値で問題が起きるものがある。ゆらぎ（4）は強さ（`BRIGHTNESS_INDEX`）が 0 だと 0 で割る（`TMR2 % 0`）。設定アプリの最小値は 1 なので普通は起きず、PIC では止まらずに何らかの値になる。ゆらぎを変更する場合は、この点も直す
- 「1 ms ごとの処理を長引かせない」のうち、PC で見つけられるのは無限ループだけ（制限時間で止める）。実機での処理時間は測れないので、重い計算やループを足したときは、実機で LED のちらつきや USB の反応を確かめてもらう

---

## 7. 困ったとき

| 症状 | 対処 |
|---|---|
| `python` で Microsoft Store が開く | 「設定 → アプリ → アプリの詳細設定 → アプリ実行エイリアス」で python.exe / python3.exe をオフ |
| テストで `clang-23: No such file or directory` | LLVM-MinGW の場所のパスが長すぎる（Windows の 260 文字の制限）。ユーザー名がとても長い場合などに起こりうる。LLVM-MinGW の zip を短い場所（例: `C:\llvm-mingw`）に展開してもらい、`LLVM_MINGW_DIR` にその `bin` を指定する |
| `doctor.ps1` で「C compiler ... cannot build a program」 | 公式の LLVM だけが入っていて Visual Studio が無い。LLVM-MinGW を入れる（表示される winget コマンド） |
| アプリのビルドで「ファイルがロックされている」 | 設定アプリを閉じてもらう |
| MSBuild のメッセージが文字化け | `python -I tools/modkit.py build app` などを使う（UTF-8 に変換して表示する） |
| `MMLB6_Flash` が `no MMLB6 device found` | ケーブル（充電専用でないもの）とつなぎ方を確認してもらう |
| `MMLB6_Flash` が `more than one MMLB6 device` | ボードを 1 台だけにしてもらう |
| 書き込み後、ボードが USB で認識されない | 利用者に復旧を頼む: USB を抜く → ICSP 端子 J2 の MCLR/Vpp（RA3）ピンを GND につないだまま USB を挿す（回路図 `official/20250430sch.pdf`）→ ブートモードで起動するので、ワイヤーを外してから `write` で書き直す |
| 公式ファームに戻したい | `MMLB6_Flash.exe write official/MMLB6_Ver005_20251110.hex`（設定は消える） |
