# 已做好的 mod 源码

按类型分文件夹放。这里放**完整的包**（manifest、文字、卡图）和生成它的源码，不放打好的 zip、编好的 `.wasm`。睡谷传说和幻梦之力是给大家学写法的例子：一个剧本、一组玩家卡。

| 类型 | 文件夹 | 说明 |
|---|---|---|
| 卡牌 | [`cards/pod-power-of-the-dreamlands/`](cards/pod-power-of-the-dreamlands/) | 幻梦之力 27 张玩家卡，JSON 卡语言写的完整包（游戏自带的就是这个包） |
| [玩家自制卡牌](#玩家自制卡牌) | [`cards/yc5-dragon-pole-lv5/`](cards/yc5-dragon-pole-lv5/) | 咏春棍（5 级），C 写、编成 wasm |
| 剧本 | [`scenarios/slh-the-legend-of-sleepy-hollow/`](scenarios/slh-the-legend-of-sleepy-hollow/) | 睡谷传说，用规则核心的 JSON 卡语言改写的剧本 mod（试做，0.4.2） |

公用的 C 头文件、标准库和编译脚本在 [`../sdk/`](../sdk/)。

## 玩家自制卡牌

没有独立扩展名的五组卡牌在收藏和筛选中共用一个入口“玩家自制卡牌”（`zcu`）。[分类索引](cards/groups.json) 里的 `source_pack_codes` 对应下表。读取时只合并显示分组，保留原卡号、Mod ID、版本和依赖。调查员测试包不列入玩家卡目录。

| 来源 | 原包代码 |
|---|---|
| 自制卡测试包 | `diy-test` |
| 阿卡姆的骄傲 | `pride` |
| [咏春棍（5 级）](cards/yc5-dragon-pole-lv5/) | `yc5` |
| 测试版 | `zbt` |
| 自制卡牌 | `zcu` |

其中本仓库提供咏春棍（5 级）的源码，其他四组只登记分类。以咏春棍为例，卡号仍为 `:yc5:001`，清单中的 `pack_code` 仍为 `yc5`，`front.pack_name` 显示为“玩家自制卡牌”。有独立扩展名的幻梦之力保留原分组。

> English: source of finished mods, grouped by kind (`cards/`, `scenarios/`). Source and data only — no built zips or `.wasm`; card art is in each pack's `art/`.
