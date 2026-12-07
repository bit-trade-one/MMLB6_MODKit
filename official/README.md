# official/ — 公式の配布物

株式会社ビット・トレード・ワンが公式リポジトリ（https://github.com/bit-trade-one/MMLB6 ）で配布しているファイルを、変更せずに入れています。**このフォルダのファイルは変更しないでください。**

| ファイル | 内容 |
|---|---|
| `MMLB6_Ver005_20251110.hex` | 公式ファームウェア Ver005（2025-11-10）。公式に戻したいときに書き込む（ブートローダー部分を含まない、USB 書き込み用の hex） |
| `MMLB_UpdateTool.exe` | 公式の書き込みツール。設定アプリの UPDATE ボタンから起動する（`tools/build_app.sh` が設定アプリと同じフォルダにコピーする）。**Visual C++ 2010 再頒布可能パッケージ（x86）** が必要 |
| `20250430sch.pdf` | 回路図。ボードが USB で認識されなくなったときの復旧で、ICSP 端子 J2 の MCLR/Vpp（RA3）ピンの位置を確かめるのに使う |

公式ファームに戻すとき（LED の設定は消えます）:

```sh
flash/bin/Release/MMLB6_Flash.exe write official/MMLB6_Ver005_20251110.hex --no-wait
```

書き込みのあと、USB ケーブルを抜き差しします。
