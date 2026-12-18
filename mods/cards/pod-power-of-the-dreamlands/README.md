# 幻梦之力 · 规则源码 `pod`（0.3.2）

《幻梦之力》（Power of the Dreamlands）27 张玩家卡的规则，用规则核心的 **JSON 卡语言**写成（[docs/json-cards.md](../../../docs/json-cards.md)）。
游戏 1.0.0 自带这个包（设置 → Mod 里显示「自带，不能卸载」，可以关掉），**不用另外装**。

这里放出来是给做 mod 的人当例子：玩家卡（支援、事件、技能）的能力、反应、修正、搜索、技能检定、入梦，基本都能在这 27 张里找到写法。

**只有规则，没有卡图和卡文。** 这是官方卡，卡图和官方中文卡文不放进本仓库；所以这里没有 manifest 里的 `front`、`catalog`、`art`，也没有 `text.json`，不能直接打成 zip 安装。

| 文件 | 内容 |
|---|---|
| `rules.json` | 游戏自带版交给规则核心的部分：每张卡的 `code` `kind` `type` `name` `def` `meta`。**照抄写法看这个** |
| `common.py` | 写卡用的小函数（`tag`、`criteria`、`choose_from`、入梦相关的匹配器……） |
| `logic.py` | A 组（普通入梦卡）、H 组（与入梦无关）的卡 |
| `logic_bc.py` | B 组（移除梦境标记）、C 组（移动梦境标记） |
| `logic_de.py` | D 组（放梦境标记当费用）、E 组（把支援翻至背面朝上） |
| `logic_fg.py` | F 组（直接打出入梦卡）、G 组（看梦境标记数） |
| `card-stats.json` | 各卡的梦境值（`logic_fg.py` 用） |

`logic*.py` 里每张卡一段，`LOGIC["卡号"]` 就是这张卡的 `meta`（其中的 `"def"` 键会并进卡面）；按钮文字用 `text(键, 中文, 英文)` 写进 `TEXT`。
游戏里的生成器把它们和完整卡表拼成 manifest；生成器读的是官方卡表，没有放出来。

## 入梦是怎么做的

「梦境X」的规则（入梦、回合开始移除梦境标记、移光翻开、每人最多 3 张）在规则核心里，任何 mod 都能用：
卡的 `meta` 写 `"dreaming": X` 就行。卡只写自己特别的地方，用 6 个入梦步骤：`dream` `removeDream` `moveDream` `placeDream` `flipFacedown` `playDreaming`（[json-cards.md](../../../docs/json-cards.md) §5.3、§9）。
入梦中的卡牌在核心里是一张代理支援，卡号 `c:dreaming:001`（`common.py` 的 `DREAMING_CARD`）。

> English: rules source of the 27 Power of the Dreamlands player cards, written in the core's JSON card language. The game ships this pack built in.
> Only the rules are here (`rules.json`, `logic*.py`); official card art and text are not included.
