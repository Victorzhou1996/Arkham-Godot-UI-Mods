# 示例调查员包：myinv（游戏 1.0.1 起）

一名自制调查员「示例调查员」（`:myinv:001`）和一张签名支援「示例透镜」（`:myinv:002`），能直接装进游戏。写法说明见 [docs/json-cards.md](../../docs/json-cards.md) §11。

| 文件 | 内容 |
|---|---|
| `manifest.json` | 两张卡：属性、能力、远古印记（`meta`），界面文字和组牌规则（`front`），规则核心的组牌校验（`catalog`） |
| `text.json` | 能力按钮的中英文文字 |

示例调查员：意志3 智力4 战斗2 敏捷3，生命值7、神智值7。

- [fast] 每轮限一次：获得1资源。
- 远古印记效果：+1。如果你检定成功，获得1资源。
- 牌库构建：探求者卡牌等级0-5，守卫者卡牌等级0-2，中立卡牌等级0-5；必带示例透镜和1张随机基础弱点。

没有卡图：不写 `art` 时用空白卡面。自己做的时候加上：

- `"art"`：调查员卡正面；`"artBack"`：背面。
- `"portrait"`：竖版的头像小卡，牌桌上用；不写就从卡图上裁。

## 装上试试

1. 把这个文件夹压成 zip，游戏里 设置 → Mod → 从 zip 安装… → 重启。1.0.0 装不了，要先更新到 1.0.1。
2. 组牌工坊新建牌组，调查员里找「示例调查员」。
3. 组满 30 张，带上示例透镜和一张基础弱点，开一局。

## 改成你自己的

- 换掉包名 `id`、卡号前缀 `:myinv:`、`pack_code`，`text.json` 的键不用改，但规则里的 `$mod.myinv.…` 要跟着包名改。
- `front` 和 `catalog` 里的 `deck_options`、`deck_requirements` 要写得一模一样：前一份给组牌工坊，后一份给规则核心。
- 签名卡的 `restrictions` 写调查员的卡号。

> English: a minimal investigator mod (needs game 1.0.1). Stats, abilities and the elder sign live in `meta`; `deck_options` / `deck_requirements` must be the same in `front` and `catalog`.
