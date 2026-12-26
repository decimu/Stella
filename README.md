# Stella
<p align="center">
This mod is not affiliated with Among Us or Innersloth LLC, and the content contained therein is not endorsed or otherwise sponsored by Innersloth LLC. Portions of the materials contained herein are property of Innersloth LLC. © Innersloth LLC.</p>

![Stella](docs/cover.png)

Among Us の MOD「[Nebula on the Ship](https://github.com/Dolly1016/Nebula)」向けのアドオンです。試験的に導入される役職を楽しめます。

## 導入方法

1. Nebula on the Ship を導入した Among Us を一度起動し、ゲームのフォルダ（`Among Us.exe` があるフォルダ）に `Addons` フォルダが作られていることを確認します。
2. [Releases](https://github.com/decimu/Stella/releases) から、最新版の `Stella.addon` をダウンロードします。
   - 同じページにある「Source code (zip)」は配布用のファイルではありません。こちらは使わないでください。
3. `Stella.addon` を**そのまま** `Addons` フォルダへ入れます。

   ```
   Among Us/
   ├─ Among Us.exe
   └─ Addons/
      └─ Stella.addon
   ```

   - 新しい版に入れ替えるときは、古い `Stella.addon` を上書きしてください。
   - 一緒に遊ぶ全員が、同じ版の `Stella.addon` を入れてください。版が違うと同じ部屋に入れません。

4. ゲームを起動し、メインメニューのアドオン一覧に「Stella」が表示されていれば導入完了です。

## 開発者向け

- 開発中は `Stella` フォルダをそのまま `Addons` フォルダに置くと、Nebula の DevStudio からフォルダとして読み込めます。
- `Stella/Scripts/` 内の C# スクリプトがゲーム起動時に読み込まれます。
- 本家の API を参照する場合は、リポジトリ直下に [Nebula](https://github.com/Dolly1016/Nebula-Public) を `Nebula-Public/` としてクローンしてください（`.gitignore` で除外済み）。

### Nebula-Public を最新にする

`Nebula-Public/` は浅いクローン（`--depth 1`）なので、`git pull` ではなく、最新の1コミットだけを取得して置き換えます。リポジトリ直下で次の2行を実行してください。

```powershell
git -C Nebula-Public fetch --depth 1 origin master
git -C Nebula-Public reset --hard origin/master
```

- 1行目で、本家の最新の状態だけをダウンロードします。
- 2行目で、手元のフォルダをその状態に置き換えます。`--hard` は手元の変更を消しますが、`Nebula-Public/` は参照用のフォルダなので問題ありません。

## 作者

Toa(Decimu.)
