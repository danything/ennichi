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
| [よねおやじ旧車催事暦](https://www.midoriga-oka.com/yog/ivc2612.htm) | 旧車 (月ごと、Shift_JIS) | 利用規約が見当たらない ([使い方](https://www.midoriga-oka.com/yog/torisetu.htm)) | 無い | 専用。今月から、ページがある月まで (最長 12 か月) |
| [カーイベントナビ](https://careventnavi.jp/) | SNS の告知から作った記事 | 禁止の記載なし ([このサイトについて](https://careventnavi.jp/about/)) | `/wp-admin/` だけ禁止 | 一覧 (20 ページほど) から専用。記事は 600 本ほどあるので開かない。消防と警察の催し、1 か月を超える展示は除く |
| [カーレンダー](https://event.carlife.dev/calendar) | 全国。Instagram と X の告知から集めたもの | 利用規約が見当たらない | 無い | 一覧から詳細のページを専用で読む |
| [showono.com](https://showono.com/carevent2027-1/) | アメ車・カスタム系。月ごとのまとめ記事 | 利用規約が見当たらない | `/wp-admin/` だけ禁止 | 月 1 記事を専用で読む。記事は「カーイベント」のタグの一覧で見つける (RSS は 10 本で流れる) |
| [MOONEYES](https://www.mooneyes.co.jp/events-reports/) (2026-12-25 に確認) | アメ車・カスタム系。自社の催しと、出店する全国の催し | 利用規約が見当たらない ([プライバシーポリシー](https://www.mooneyes.co.jp/p_p/)だけ) | 中身が空で、禁止なし | 年間の予定の 1 ページだけを専用で読む。店の休みと福袋、場所の後ろの (横浜) などから県の決まらないもの (国外) は除く。「場所未定」は県なしで取る |
| [ナップス](https://shops.naps-jp.com/sale_cat/meeting/) (2026-12-27 に確認) | バイク用品店の店先で開く、車種別などのミーティング。主催者の公式 | 店舗サイトに利用規約が見当たらない。通販サイトの[利用規約](https://www.naps-jp.com/Page/guide_member.aspx)にも取得の禁止なし | `/wp-admin/` だけ禁止 | 「ミーティングイベント」の分類の一覧から、詳細のページを専用で読む。売り出し・特典・講座の分類は取らない |

### 見張るページ

主催者の公式ページ。SHOUEI に載らない催しがある。残すのは日付などの事実と、変わったかを見るためのハッシュだけで、本文は残さない。法律の範囲を超える複製を禁じるだけのところは、この使い方なら自分用に取ってよいと判断した。

| 催し | ページ | 次回 | 規約と robots.txt |
| --- | --- | --- | --- |
| なにわ旧車部品交換会 (大阪・舞洲) | [日本スワップミート協会](https://swapmeet.ne.jp/info/placedetail.html?placeId=P012) | 2027-03-28 | [規約](https://swapmeet.ne.jp/policy/)に取得の禁止なし。robots.txt は無い |
| オールドタイムラン スワップミート (栃木・渡良瀬) | [公式](https://oldtimerun.info/swapmeet_overview/) | 2027-03-21 | 利用規約が見当たらない。`/wp-admin/` だけ禁止 |
| バイパラスワップミート (静岡・函南) | [バイカーズパラダイス南箱根](https://www.bipa.jp/) | 2027-03-20 | [規約](https://www.bipa.jp/site-policy/)は、法律で認められる範囲を超える複製を禁じる。robots.txt は無い |
| アサクラメント、New Year Show (福岡・久留米) | [主催者のブログ](https://ameblo.jp/ftwshow/) | 2027-01-17、03-14 | [Ameba の規約](https://helps.ameba.jp/rules/post_104.html)に取得の禁止は見当たらない。robots.txt は一般の bot に引数付きの URL だけ禁止。RSS は robots.txt が 403 なので使わない |
| 四国部品交換会 (徳島) | [告知を載せる店のブログ](https://ameblo.jp/johnbullr024/) | 2027-04-18 | 同上 |
| キャンピングカーショー (全国) | [JRVA](https://jrva-event.com/) | 2027-02-05 ほか | [規約](https://jrva-event.com/terms/)は、法律で認められる範囲を超える複製を禁じる。`/wp/wp-admin/` だけ禁止 |
| 昭和レトロカーミート (千葉・蘇我。スワップミートの出店あり) | [八重洲出版の公式](https://retrocar.yaesu-net.co.jp/) (2026-12-27 に確認) | 未発表 (前回は 2026-10-18) | 利用規約が見当たらない。robots.txt は無い |

法人向けと大規模な催し (オートモーティブワールド、IAAE、オートサービスショーなど) は年に 1 回なので、自動で取らず手で入れる。

## 条件つき

| 情報源 | 規約 | 扱い |
| --- | --- | --- |
| [Webike イベント NAVI](https://event.webike.net/event) | [利用規約](https://www.webike.net/helpdesk/terms/general-terms/)は、私的複製などを超える利用と、承諾の無い複製・転載・再利用を禁じる。robots.txt は 60 秒の間隔を求め、`/api/` を禁じる | 私的利用に収まるかが読み切れない。**保留**。バイクの催しが足りなければ、先に問い合わせる |
| [イベントマニア](https://www.mach5.jp/eventmania/) | [利用規約](https://www.mach5.jp/eventmania/eventkiyaku.php) 第2条は、入手した情報を私的利用の範囲を超えて複製などすることを禁じる | Webike と同じ理由で**保留** |
| [ウォーカープラス](https://www.walkerplus.com/) | [利用規約](https://www.walkerplus.com/info/rules.html)は私的利用だけを認め、[掲載ポリシー](https://www.walkerplus.com/info/editorialpolicy.html)は無断利用を禁じる | 一般のフリマが中心なので**使わない** |
| X | [利用規約](https://x.com/en/tos)は、書面の許可の無いスクレイピングを禁じる | 画面は取らない。**公式の API** と oEmbed を使う |
| Instagram | 許可の無い自動取得は規約で禁止 (Meta の規約のページは自動で開けず、**本文は未確認**) | 画面は取らない。**公式の API** を使う |
| Tavily の検索 API | [規約](https://www.tavily.com/terms)に、結果の保存を禁じる条項は見当たらない | 題名と抜粋を読む。規約で取れないサイトは対象から外す |

## 規約で取れない

| 情報源 | 禁止の内容 | 欲しいもの | 相談 |
| --- | --- | --- | --- |
| [みんカラ](https://minkara.carview.co.jp/) (LINEヤフー) | [利用規約](https://minkara.carview.co.jp/terms/minkara.aspx) 第8条: 事前の許可なく、自動化した手段でデータを取得・アクセス・複製すること | イベントカレンダー、主催者のブログの告知 | [案 1](inquiries.md)、2026-12-24 に送信、同日に不可の返事 |
| [J-messe](https://www.jetro.go.jp/j-messe/) (ジェトロ) | [利用規約](https://www.jetro.go.jp/legal/): 事前の許可なくコンテンツを複製・頒布・変更・表示すること | 自動車・部品・整備の見本市の日程 | [案 2](inquiries.md)、2026-12-24 に送信、同日に不可の返事。ページも削除された |
| [カーイベントマップ](https://carevents.jp/) | [このサイトについて](https://carevents.jp/about.html): 掲載情報をプログラムで機械的にまとめて取得すること | 全国の催し。1 月以降で 433 件 | [案 3](inquiries.md)、2026-12-24 に送信、2026-12-25 に不可の返事 |
| [CARTUNE](https://cartune.co.jp/) | [規約](https://cartune.co.jp/terms) 第 9 条: 「弊社または他のユーザーの情報の収集のみを目的とする行為」 | オフ会の告知。カーイベントマップも元にしている | 2026-12-24 に送った |
| [バイクブロス](https://news.bikebros.co.jp/event/) (プロトコーポレーション) | [利用規約](https://www.goobike.com/info/tos.html) (グーバイクと共通) 第2条 (4): 自動化された手段でアクセスすること。robots.txt は禁じていない | バイクの催し | [案 5](inquiries.md)、2026-12-25 に送信、返事待ち |
| [ひたちなかガレージセール](https://hitachinakagarese.livedoor.blog/) | [ライブドアの規約](https://www.livedoor.com/rules/) 1.4.1: 自動化された手段での取得 | 主催者の公式。茨城でほぼ毎月。SHOUEI にも載るが、先の回は公式にしか無い (12/24 の時点) | 連絡先が見つからない。SHOUEI に載ったものだけを使う |

許可が出るまでは取らない。みんカラにしか告知が無い主催者 (武蔵野ガレージセールなど) は、SHOUEI の掲載で足りるかを見る。

## 調べて使わないもの

- **自治体のオープンデータ** (12 本と BODIK の API): スワップミート・部品交換会・旧車の、これからの催しは 0 件。
- **CARJAM、二輪四輪オフマップ:** 上のサイトの寄せ集めで、日付の間違いがある。
- **会場の予定表** (サーキット、展示場): レースが中心で、欲しい催しがほとんど無い。
- **ジモティー、Google ニュースの RSS、浜名湖 2&4 スワップミートのブログ:** 規約か robots.txt が自動の取得を禁じる。
- **Peatix、Eventbrite、Meetup、Ticketmaster、PredictHQ:** 使える検索の API が無いか、有料か、日本が対象外か、保存を禁じる。

### 2026-12-27 に調べた 11 サイト

どれも取らない。規約の理由が無いところも、これからの催しの一覧が無い。

| サイト | 理由 |
| --- | --- |
| [2りんかん](https://2rinkan.jp/event/) | 店先のミーティングと「2りんかん祭り」があるが、[Q&A](https://2rinkan.jp/company/qa.html) とページの下で、許可の無い複製と転用を禁じる。**許可が出れば使いたい** |
| [webオートバイ](https://www.autoby.jp/) | [利用規約](https://www.autoby.jp/terms) 4-4: サービスの利用以外の目的での複製と保存を、書面の許可なしでは禁じる。催しは記事の中にだけある |
| [バイクのニュース](https://bike-news.jp/) | [サイトの説明](https://bike-news.jp/about)で、無断の転用と複製を禁じる。催しの一覧は無い |
| [AUTOCAR JAPAN](https://www.autocar.jp/) | [著作権のページ](https://www.autocar.jp/copyright/)で、許諾の無い複製・転用などを断っている。催しの一覧は見当たらない |
| [MOBY](https://car-moby.jp/article/event/) | [サイトポリシー](https://car-moby.jp/article/sitepolicy/)で、無断の複製を禁じる。催しは終わった後の記事が中心 |
| [Time Out Tokyo](https://www.timeout.jp/tokyo/ja) | [利用規約](https://www.timeout.jp/tokyo/ja/terms-use)で、許可の無い複製・転載を禁じる。車の催しの一覧も見当たらない |
| [webCG](https://www.webcg.net/) | [著作権のページ](https://www.webcg.net/list/info/right_privacy)は私的使用を認めるが、催しの一覧が見当たらない |
| [アップガレージ](https://www.upgarage.com/) | サイトマップに催しのページが見当たらない。[利用規約](https://www.upgarage.com/terms)は JS で出るページで、本文は未確認 |
| [オールドタイマー](https://www.yaesu-net.co.jp/magazine/oldtimer/) (八重洲出版) | 雑誌の案内で、催しの一覧が見当たらない。自社の催しは、上の「見張るページ」に入れた |
| [レッツゴー4WD](https://www.bunyusha-p.com/) (文友舎) | 雑誌の案内で、催しの一覧が見当たらない |
| [骨董市サイト](https://kottouichi.jp/) | 規約も robots.txt も無いが、骨董市だけで、車とバイクの催しではない |

## 公開するとき

自分以外に見せるなら、上の「取る」も含めて、**掲載元すべてに許可を取ってから**にする。他サイトが集めた一覧の出し直しになり、私的利用には当たらないため。許可の無いものは外す。
