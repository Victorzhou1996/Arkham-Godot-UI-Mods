# 幻梦之力 · mod 包 `pod`（0.3.2）

《幻梦之力》（Power of the Dreamlands）27 张玩家卡，用规则核心的 **JSON 卡语言**写成的完整 mod 包（[docs/json-cards.md](../../../docs/json-cards.md)）。
游戏 1.0.1 自带的就是这个包（设置 → Mod 里显示「自带，不能卸载」，可以关掉）；这里的 `manifest.json`、`text.json` 和游戏里的一模一样。

给做 mod 的人当例子：玩家卡（支援、事件、技能）的能力、反应、修正、搜索、技能检定、入梦，基本都能在这 27 张里找到写法。

| 文件 | 内容 |
|---|---|
| `manifest.json` | 完整的包清单：每张卡的规则（`def`、`meta`）、卡面（`front`）、组牌目录（`catalog`）、卡图。**照抄写法看这个** |
| `text.json` | 规则里用到的中英文文字（按钮、选项、提示） |
| `art/` | 27 张中文卡图 |
| `gen.py` | 生成器：读卡表和规则，写出 `manifest.json`、`text.json`。`python -I gen.py` |
| `cards-src.json` | 卡表（ArkhamDB 字段写法）：费用、等级、梦境值、图标、槽位、特性、中英文卡名和卡文（官方中文） |
| `common.py` | 写卡用的小函数（`tag`、`criteria`、`choose_from`、入梦相关的匹配器……） |
| `logic.py` | A 组（普通入梦卡）、H 组（与入梦无关）的规则 |
| `logic_bc.py` | B 组（移除梦境标记）、C 组（移动梦境标记） |
| `logic_de.py` | D 组（放梦境标记当费用）、E 组（把支援翻至背面朝上） |
| `logic_fg.py` | F 组（直接打出入梦卡）、G 组（看梦境标记数） |

## 怎么改、怎么装

1. 改 `logic*.py`（规则）或 `cards-src.json`（卡面），跑 `python -I gen.py`，`manifest.json` 和 `text.json` 就更新了。
   `logic*.py` 里每张卡一段，`LOGIC["卡号"]` 就是这张卡的 `meta`（其中的 `"def"` 键会并进卡面）；按钮文字用 `text(键, 中文, 英文)` 写进 `TEXT`。
2. 打 zip 装进游戏。**游戏已经自带同名的包**，直接装会被拒（「和游戏自带的 mod 同名」）；拿它改着玩时，先把 `gen.py` 里的 `"id": "pod"` 和卡号前缀（`common.py` 的 `P = ":pod:"`）换成你自己的。
3. 改了规则再发新版时，把上一版的规则指纹加进 `gen.py` 里的 `compatSha256`，用旧版存的档才读得了（[docs/manifest.md](../../../docs/manifest.md) §6）。

## 入梦是怎么做的

「梦境X」的规则（入梦、回合开始移除梦境标记、移光翻开、每人最多 3 张）在规则核心里，任何 mod 都能用：
卡的 `meta` 写 `"dreaming": X` 就行。卡只写自己特别的地方，用 6 个入梦步骤：`dream` `removeDream` `moveDream` `placeDream` `flipFacedown` `playDreaming`（[json-cards.md](../../../docs/json-cards.md) §5.3、§9）。
入梦中的卡牌在核心里是一张代理支援，卡号 `c:dreaming:001`（`common.py` 的 `DREAMING_CARD`）。

1.0.1 起的算法：

- **入梦使用时算「打出」**：会触发「你打出一张卡牌后」，也受「不能打出」的限制。
- **翻开时**支援算「进场」，事件直接结算，都不算再次打出。
- 可以「如同在手牌中」打出的卡牌（比如牌库顶的牌）也可以入梦。

## 版权

《幻梦之力》是 Fantasy Flight Games 的官方卡；卡名、卡文、卡图的权利归原权利人，中文卡文和卡图是汉化组的官方中文版。放在这里只作 mod 写法的学习例子。

> English: the complete Power of the Dreamlands mod (27 player cards) written in the core's JSON card language — the same pack the game ships built in.
> `gen.py` rebuilds `manifest.json` and `text.json` from `cards-src.json` and `logic*.py`. Card names, text and art belong to their rights holders.
