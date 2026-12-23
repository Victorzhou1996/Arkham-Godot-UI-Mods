# 调查员接口第三组

开发版的包使用 `api: 2`，在 manifest 顶层声明 `"requiresFeatures":["hooks-v1","hooks-v3"]`。旧版缺失功能时安装预览会提示升级。已有包无需追加声明。[完整调查员示例](../../examples/hooks-v3/manifest.json) 已含下例。移植到自己的调查员时，将下例合并到 `cards[0].meta`，保留原有属性和能力。已有 `_hooks` 时合并条目，每个条目独立使用。

```json
{
  "_hooks": [
    {"hook":"onResolvePlayerCard","kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$id"},"alone":true},
    {"hook":"onFightTreachery","kind":"treachery","matcher":{"tag":"TreacheryIs","contents":"01164"},"difficulty":2},
    {"hook":"onEncounterTest","kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$id"},"takeForOthers":true}
  ],
  "extraDeck":{"size":2,"type":"event","trait":"Insight","discount":1}
}
```

## 四项效果

| 作者入口 | 作用及限制 |
| --- | --- |
| `onResolvePlayerCard` | `alone:true` 为匹配的调查员添加 `AsIfAloneForPlayerCards`。玩家卡检查 `InvestigatorIsAlone` 时视为独处，玩家卡结算中按自己所在地点寻找调查员时只选到自己。实际位置不变，其他调查员的视角、遭遇卡和任意全局查询不因此隔离。 |
| `onFightTreachery` | 为匹配的场上诡计添加 `FightableEncounterTreachery`。同地点调查员可使用基础战斗行动，成功弃置该诡计，失败保留。难度为 0 至 100 的整数，多项取最小值。范围限诡计，不能套到整副遭遇牌或随意使用武器能力。 |
| `onEncounterTest` | `takeForOthers:true` 为匹配的调查员添加 `CanTakeEncounterTestForOthers`。遭遇诡计引发的非行动检定开始前，原检定者选自己照常检定，选他人则由对方检定。按检定失败者分配的后果随检定转移。要让失败后果仍归原调查员，在检定开始时给原调查员加本次检定的 `ResolvesFailedEffects` 修正。打诡计的战斗检定仍由行动者执行。 |
| `extraDeck` | 仅用于带 front 和 catalog 的 JSON 调查员，声明一个额外牌库。与前三项并列写在 meta 中，不占用钩子或模块槽位。 |

前三项可以使用原有的 `if`、`each`、`let` 和同包 `wasmCall`。调查员来源用 `$id` 指向自身。支援来源要按实际控制者选人。诡计匹配的是能被攻击的目标，授予范围会影响其他玩家。

将第三个条目换成下面的例子，在包根目录放入由 [hooks.c](../../sdk/hybrid/hooks.c) 编译的 hooks.wasm，manifest 顶层设置 `"wasm":"hooks.wasm"`。槽位 12 用 AHJ1 修正模式返回 `{"modifierJson":[{"tag":"CanTakeEncounterTestForOthers"}]}`。

```json
{"hook":"onEncounterTest","kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$id"},"wasmCall":{"slot":12}}
```

## 额外牌库

先按普通规则组好主牌组，再到工坊的「额外」页用 + 或 − 选择实体牌。这些牌仍计入主牌组总数、经验和张数限制。弱点和永久牌不可选。升级或移除主牌组里的牌后，回到「额外」页移除失效选择，再选新牌。

- `size` 必填，1 至 50 的整数，必须选满。
- `type` 可省略，指定时填 `event`、`asset` 或 `skill`。
- `trait` 可省略，指定时填一个英文特性名，不带句点。忽略大小写，按完整特性匹配。类型与特性同时声明时要同时满足。
- `discount` 默认为 0，可填 0 至 20 的整数，用于从直觉牌库打出时的资源减费。技能牌走投入。
- 保留字段 `extra_deck_config` 由加载器写入 front 和 catalog。禁止手填或用 build 覆写，不能和 `side_deck_options`、`side_deck_requirements` 混用。

例子中可从已持有的两张 01037 选出两张。导出时 slots 保留两张，牌组的 meta 文本解码后含 `"attachments_:tinv:001":"01037,01037"`。键名由 `attachments_` 和原始调查员号拼接，值为逗号分隔的原始卡号，不加核心的 c 前缀。不再写入 `extra_deck`。开局分成独立的直觉牌库，调查阶段自动揭示顶牌。

## 01164 的行动费用

示例用 01164 验证战斗。它在你的威胁区时，本回合第一次移动、战斗或躲避要额外花费一次行动。如果战斗是三者中的第一次，自己攻击需两次行动。同地点队友攻击这张牌通常只需一次。战斗失败仍消耗行动，诡计留场。它在回合结束时引发的检定也可由具有代检定能力的其他调查员承担。

## 排错

安装失败先按提示核对包名、卡号以及 `meta._hooks[i]` 或 `meta.extraDeck` 字段。若使用的核心没有 hooks-v3，换用配套开发版。若工坊拒绝保存，逐项核对持有副本数、所选类型和完整特性。完整命令见[社区贡献规范](COMMUNITY-CONTRIBUTING.md)。
