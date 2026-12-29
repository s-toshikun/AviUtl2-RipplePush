# RipplePush

AviUtl2 でオブジェクトを伸ばした分だけ後続を押し出し、短くした分だけ詰めるプラグインです。複数のレイヤーで、選択したオブジェクトを同じ秒数・フレーム数に一括変更できます。

どちらの操作画面でも、初期値は選択中で最も長いオブジェクトの長さです。縦に重なる組は、各組の最長オブジェクトに開始位置を揃えます。後続移動をオフにして伸ばすと、未選択の後続にぶつかる手前で止まります。

## ダウンロード

[Releases](https://github.com/s-toshikun/AviUtl2-RipplePush/releases) の Assets から **RipplePush-v数字.zip** をダウンロードしてください。Source code は開発者向けです。

Windows x64 ／ AviUtl ExEdit2 2.1.24 向け。初回はプロジェクトのコピーでお試しください。

## インストール

AviUtl2 を終了し、旧版の TLPhotoRipple.aux2 を Plugin の外に退避してから、RipplePush.aux2 だけを data/Plugin に置きます。

## 表示 → RipplePush

![操作パネル](Panel.png)

タイムラインの選択に追従します。矢印で微調整するか、長さを入力して「適用」または Enter で反映します。「取消」で同じ選択の一連の変更を戻します。

「短いオブジェクトは伸縮しない」をオンにすると、各組の短いオブジェクトは元の長さを保ったまま開始位置を揃えます。

## 右クリック → プラグイン → RipplePush

![時間指定](Quick.png)

中間点の扱いを選び、時間を指定して OK または Enter で一度だけ変更します。Esc で中止できます。表示版の「短いオブジェクトは伸縮しない」がオフのときと同じ動作です。

[操作説明・検証範囲](README.txt) ｜ [CC0 1.0 Universal](LICENSE.txt) ｜ [ソースコード](Source/)

## ビルド

Windows x64、.NET Framework 4.8 の環境で Source 内の build.cmd を実行すると、プラグインをビルドして模擬テストを実行します。AviUtl2 本体での動作確認は別途必要です。

