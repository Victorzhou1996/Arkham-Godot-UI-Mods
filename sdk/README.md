# C / wasm 的 SDK

开发版 JSON 卡调用同包 Wasm 时，请用 [AHJ1 头文件](hybrid/arkham_hybrid.h)、[示例](hybrid/hybrid.c)和[编译及复验说明](../docs/dev/MOD-JSON-WASM.md#本机复验)。[hooks.c](hybrid/hooks.c) 展示修正槽位 10、11、12。下表是原有独立 Wasm 卡的 SDK。

| 文件 | 内容 |
|---|---|
| `arkham_mod.h` | C 写卡用的头文件（事件、事实、指令） |
| `ahstd.c` | mod 公用标准库，编成 `ahstd.wasm` 随游戏带 |
| `build.sh` | 编译脚本（clang，`--target=wasm32`）。原脚本按游戏仓库的目录写的，在这个仓库用时把路径改成 `sdk/` 和 `mods/cards/<包>/` |

> English: C header, shared standard library and build script for wasm card mods.
