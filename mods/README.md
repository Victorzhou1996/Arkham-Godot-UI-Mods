# 已做好的 mod 源码

按类型分文件夹放。这里只放**源码和数据**，不放打好的 zip、编好的 `.wasm`；卡图在各包的 `art/` 里。

| 类型 | 文件夹 | 说明 |
|---|---|---|
| 卡牌 | [`cards/pod-power-of-the-dreamlands/`](cards/pod-power-of-the-dreamlands/) | 幻梦之力 27 张玩家卡的规则，JSON 卡语言写（游戏自带这个包；这里只有规则，没有卡图和卡文） |
| 卡牌 | [`cards/yc5-dragon-pole-lv5/`](cards/yc5-dragon-pole-lv5/) | 咏春棍（5 级），自制卡，C 写、编成 wasm |
| 剧本 | [`scenarios/slh-the-legend-of-sleepy-hollow/`](scenarios/slh-the-legend-of-sleepy-hollow/) | 睡谷传说，用规则核心的 JSON 卡语言改写的剧本 mod（试做，0.4.2） |

公用的 C 头文件、标准库和编译脚本在 [`../sdk/`](../sdk/)。

> English: source of finished mods, grouped by kind (`cards/`, `scenarios/`). Source and data only — no built zips or `.wasm`; card art is in each pack's `art/`.
