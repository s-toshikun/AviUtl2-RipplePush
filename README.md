# RipplePush

AviUtl2 のTL上で、オブジェクトを揃えて伸ばし、その分だけ**後続のオブジェクトを押し出し**、短くした分だけ詰めることも可能なプラグインです。複数のレイヤーで、選択したオブジェクトを同じ秒数・フレーム数に一括変更できます。

伸ばした際、中間点の扱いを 比例配置・前に揃える・後ろに揃える から選べるようにしてあります。

何か後から追加しなくちゃいけない場合、「空のフレームの挿入」だけだと調整が大変になったりしたときの修正や、スライドショーの制作といった用途で捗ると思います。

## ダウンロード

[Releases](https://github.com/s-toshikun/AviUtl2-RipplePush/releases) の Assets から **RipplePush-v数字.zip** をダウンロードしてください。Source code は開発者向けです。

Windows x64 ／ AviUtl ExEdit2 2.1.24 向け。初回はプロジェクトのコピーでお試しください。

## インストール

AviUtl2 を終了し、旧版の TLPhotoRipple.aux2 を Plugin の外に退避してから、RipplePush.aux2 だけを .../Plugin/ 以下に置く、いつものやり方です。

## 使用方法

表示メニューからダイアログボックスを表示させたまま使う方法と、TL上で右クリックし、呼び出す方法の2つがあります。

### 表示 → RipplePush

![操作パネル](Panel.png)

タイムラインの選択に追従します。矢印で微調整するか、長さを入力して Enter を押します。

### 右クリック → プラグイン → RipplePush

![時間指定](Quick.png)

中間点の扱いを選び、時間を指定して OK または Enter で一度だけ変更します。Esc で中止できます。

## ビルド

Windows x64、.NET Framework 4.8 の環境で Source 内の build.cmd を実行すると、プラグインをビルドして模擬テストを実行します。AviUtl2 本体での動作確認は別途必要です。

## その他

[操作説明・検証範囲](README.txt) ｜ [CC0 1.0 Universal](LICENSE.txt) ｜ [ソースコード](Source/)

本ソフトウェアは2026年12月28日に開発を開始し、生成AI（OpenAI ChatGPT／Codex）を活用して制作されました。
