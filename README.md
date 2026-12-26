# ennichi

車のイベント (スワップミート・部品交換会・フリマ・展示会) を集めて、ジャンルを付け、カレンダーに出すアプリ。名前は縁日から。

いまは掲載サイト 7 つを取り、画面と iCal の購読 URL に出します。まず自分用に作り、役に立つものになればアプリも公開するかもしれません。

- [設計](docs/design.md)
- [情報源と規約](docs/sources.md): どこから取るか、規約で取れないところ
- [打診のメールの案](docs/inquiries.md): 規約で取れないところへの相談

## 環境変数

| 名前 | 既定 | 中身 |
| --- | --- | --- |
| `PUBLIC_URL` | (必須) | 外から見た origin (`https://ennichi.example`)。OIDC の戻り先は `<PUBLIC_URL>/login/callback` |
| `OIDC_ISSUER` | (必須) | IdP の issuer (Entra ID は `https://login.microsoftonline.com/<テナント>/v2.0`) |
| `OIDC_CLIENT_ID`・`OIDC_CLIENT_SECRET` | (必須) | IdP に登録したアプリ |
| `OIDC_ROLE` | `user` | 通すアプリのロール (ID トークンの `roles`) |
| `DB_PATH` | `data/ennichi.db` | SQLite のファイル。同じフォルダの `keys/` にログインの鍵を置く |
| `PORT` | `8080` | 待ち受け。平文の HTTP なので、前に HTTPS の Gateway を置く |

コンテナは `ghcr.io/danything/ennichi` です。利用者は uid 1000 で、`/app/data` にボリュームを付けます。

ログインが要らないのは `/healthz`、CSS・JS とアイコン、`/ical/<長い文字列>.ics` だけです。購読 URL はアプリのログに出ません。前に置く Gateway やプロキシのアクセスログにも、`/ical/` のパスを残さないでください。

## 開発

```sh
dotnet run --project tests/Ennichi.Tests
```

`dotnet run --project src/Ennichi` で起動すると、掲載サイトを実際に取ります (同じサイトへは 10 秒ずつ空け、1 日 1 回)。画面の CSS の一部 (Blades) と、ページ移動を速くする JS ([sutto](https://github.com/danything/sutto)) は Dockerfile が取るので、見た目と動きはイメージで確かめます。手元では何度も起動し直さず、`data/ennichi.db` を残しておいてください。
