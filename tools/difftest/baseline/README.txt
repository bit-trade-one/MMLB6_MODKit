tools/difftest/baseline : 差分テストの基準（変更しない）

公開時点のファーム 0.0.5c（firmware/ と同じ内容）の main.c / l_lib.c / l_lib.h / app.h の固定コピー。
tools/verify_all.sh は、firmware/ の既存の処理（パターン 0-7 の LED 処理、USB コマンド処理、起動時の設定の読み込み）が
これと同じ結果になるかを比べる。テストを通すために、このフォルダを書き換えてはいけない（AGENTS.md 5 章）。
