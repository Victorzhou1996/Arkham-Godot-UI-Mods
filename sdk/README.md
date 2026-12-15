# C / wasm 的 SDK

| 文件 | 内容 |
|---|---|
| `arkham_mod.h` | C 写卡用的头文件（事件、事实、指令） |
| `ahstd.c` | mod 公用标准库，编成 `ahstd.wasm` 随游戏带 |
| `build.sh` | 编译脚本（clang，`--target=wasm32`）。原脚本按游戏仓库的目录写的，在这个仓库用时把路径改成 `sdk/` 和 `mods/cards/<包>/` |

> English: C header, shared standard library and build script for wasm card mods.
