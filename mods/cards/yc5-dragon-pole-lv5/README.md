# 咏春棍（5 级）· mod 包 `yc5`

自制卡，非官方。卡文和数值按设计稿写（费用 3，双手 + 法术槽位，2 意志 2 战斗；你拥有 3 个额外的法术槽位；攻击按占用的法术槽位加战斗和伤害，成功后把牌库顶 1 张放成「光环」；反应：横置并弃 1 个光环，本次攻击 +2 战斗）。完整卡文见 `yc5.c` 开头的注释。

| 文件 | 内容 |
|---|---|
| `yc5.c` | 卡的规则（C，编成 wasm） |
| `manifest.json` | 包信息和卡面数据（卡号 `:yc5:001`，光环代理卡 `:yc5:002`） |

**编译**：用 `../../../sdk/build.sh`（clang，目标 wasm32），会用到 `sdk/arkham_mod.h`。
**卡图**：`art/`（001 本卡、002 光环），用 3 级咏春棍的卡面拼改，没有新画。

> English: Dragon Pole (level 5), a homebrew card written in C and compiled to WebAssembly. Card art is in `art/`.
