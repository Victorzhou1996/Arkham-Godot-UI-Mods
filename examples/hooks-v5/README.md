# hooks-v5 · 取消击败并保留 1 点生命和神智

[断裂护符](manifest.json)（`:demostay:001`）是一张费用 1、等级 0 的中立支援。示例使用 API 2、`hooks-v1` 和 `hooks-v5`，可在游戏 1.0.4 中使用，无需编译或添加卡图。

**请用新的独立模式对局试用。** 发动反应会实际承受 1 点肉体创伤。

## 试用

1. 将本目录的 `manifest.json` 单独压成 ZIP，让清单位于压缩包根目录。在游戏「设置 → Mod」中从 ZIP 安装，启用并重启。
2. 选择能带中立 0 级道具的调查员，在牌组工坊加入「断裂护符」。打出后，让调查员本人承受足以导致击败的伤害。保持该反应允许询问。
3. 选择发动。调查员应留在场上，增加 1 点肉体创伤，剩余生命为 1。同一轮继续承受伤害或恐惧，剩余生命和神智都应至少为 1。
4. 另开一局做对照。没有其他防护效果时，放弃发动反应应照常被击败。直接阵亡、直接发疯不在保护范围内。

## 对照卡文

- `InvestigatorWouldBeDefeated` 配合 `ControlsThis`，让控制者在将被击败时选择是否发动。
- `cancelInvestigatorDefeat` 只取消当前这次击败。`SufferTrauma` 的两个数值依次为肉体创伤 1、精神创伤 0。
- `EffectRoundWindow` 限定本轮。通过 `HealthNotReducedBelow` 和 `SanityNotReducedBelow` 阻止超量伤害和恐惧，下一轮不再保底。

详见 [hooks-v5 规则](../../docs/dev/MOD-RULES-V5.md)。改写示例时请使用自己的包 ID 和卡号前缀。更改规则后用新局测试，避免旧存档找不到原规则。
