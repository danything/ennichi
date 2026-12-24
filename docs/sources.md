# 情報源と規約

2026-12-24 に、各サイトの規約・「このサイトについて」・robots.txt を読んだ結果。**自分用に 1 日 1 回取る**場合の判断で、公開する場合は下の「公開するとき」を見る。法律の専門家の確認は受けていない。

## 決まり

- 規約が自動取得や複製を禁じているところは取らない。robots.txt の禁止にも従う。
- 規約が見当たらず robots.txt も禁じていないところは、自分用なら取る。やめてほしいと言われたらすぐ止める。
- 情報源を足すときは、ここに規約の URL と判断を書いてからコードに入れる。
- 半年に 1 回、規約を読み直す。

## 取る

| 情報源 | 得意なもの | 規約 | robots.txt | 読み方 |
| --- | --- | --- | --- | --- |
| [ドレスアップカーイベント.com](https://dupcar-event.com/) | 全国のショー・ミーティング | 禁止の記載なし ([このサイトについて](https://dupcar-event.com/about/)) | 一般の bot は禁止なし。curl の名乗りは 403、`ennichi` の名乗りは 200 | JSON-LD (日付・会場・緯度経度・主催者) |
| [SHOUEI NET SHOP](https://www.shoueinetshop.com/event/) | スワップミート・部品交換会。中止も載る | 利用規約が見当たらない | `/wp-admin/` だけ禁止 | 専用 (決まった並び) |
| [エクスチェンジマート](https://exchangemart.xsrv.jp/sched.html) | 主催者の公式 | 利用規約が見当たらない | 無い | 専用 (HTML のコメントに古い注意書きがあるので除く) |
| [よねおやじ旧車催事暦](https://www.midoriga-oka.com/yog/ivc2612.htm) | 旧車 (月ごと、Shift_JIS) | 利用規約が見当たらない ([使い方](https://www.midoriga-oka.com/yog/torisetu.htm)) | 無い | 専用 |
| [カーイベントナビ](https://careventnavi.jp/) | SNS の告知から作った記事 | 禁止の記載なし ([このサイトについて](https://careventnavi.jp/about/)) | `/wp-admin/` だけ禁止 | 記事から専用 |
| [カーレンダー](https://event.carlife.dev/calendar) | 全国。Instagram と X の告知から集めたもの | 利用規約が見当たらない | 無い | 専用 |

## 条件つき

| 情報源 | 規約 | 扱い |
| --- | --- | --- |
| [Webike イベント NAVI](https://event.webike.net/event) | [利用規約](https://www.webike.net/helpdesk/terms/general-terms/)は、私的複製などを超える利用と、承諾の無い複製・転載・再利用を禁じる。robots.txt は 60 秒の間隔を求め、`/api/` を禁じる | 私的利用に収まるかが読み切れない。**保留**。バイクの催しが足りなければ、先に問い合わせる |
| [イベントマニア](https://www.mach5.jp/eventmania/) | [利用規約](https://www.mach5.jp/eventmania/eventkiyaku.php) 第2条は、入手した情報を私的利用の範囲を超えて複製などすることを禁じる | Webike と同じ理由で**保留** |
| [ウォーカープラス](https://www.walkerplus.com/) | [利用規約](https://www.walkerplus.com/info/rules.html)は私的利用だけを認め、[掲載ポリシー](https://www.walkerplus.com/info/editorialpolicy.html)は無断利用を禁じる | 一般のフリマが中心なので**使わない** |
| X | [利用規約](https://x.com/en/tos)は、書面の許可の無いスクレイピングを禁じる | 画面は取らない。**公式の API** と oEmbed を使う |
| Instagram | 許可の無い自動取得は規約で禁止 (Meta の規約のページは自動で開けず、**本文は未確認**) | 画面は取らない。**公式の API** を使う |
| Perplexity の検索 API | [規約](https://www.perplexity.ai/hub/legal/perplexity-api-terms-of-service)で、出力は使う側のもの。見せるのは自分のアプリの中だけ | 題名と抜粋を読む。規約で取れないサイトは対象から外す |

## 規約で取れない

| 情報源 | 禁止の内容 | 欲しいもの | 相談 |
| --- | --- | --- | --- |
| [みんカラ](https://minkara.carview.co.jp/) (LINEヤフー) | [利用規約](https://minkara.carview.co.jp/terms/minkara.aspx) 第8条: 事前の許可なく、自動化した手段でデータを取得・アクセス・複製すること | イベントカレンダー、主催者のブログの告知 | [案 1](inquiries.md)、未送信 |
| [J-messe](https://www.jetro.go.jp/j-messe/) (ジェトロ) | [利用規約](https://www.jetro.go.jp/legal/): 事前の許可なくコンテンツを複製・頒布・変更・表示すること | 自動車・部品・整備の見本市の日程 | [案 2](inquiries.md)、未送信 |

返事が来るまでは取らない。みんカラにしか告知が無い主催者 (武蔵野ガレージセールなど) は、SHOUEI の掲載で足りるかを見る。

## 公開するとき

自分以外に見せるなら、上の「取る」も含めて、**掲載元すべてに許可を取ってから**にする。他サイトが集めた一覧の出し直しになり、私的利用には当たらないため。許可の無いものは外す。
