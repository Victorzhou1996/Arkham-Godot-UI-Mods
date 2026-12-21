# 开发版跨区域特性、关键词与费用豁免

独处判定、战斗弃置诡计、额外牌库和代检定见 [hooks-v3](MOD-RULES-V3.md)。

本页对应调查员需求第 20、14、15 项，从 dev-20261221.4 开始支持。要求本机开发版的 `core.json` 同时列出 `hooks-v1` 和 `hooks-v2`。包根使用 `"api":2,"dev":true,"requiresFeatures":["hooks-v2"]`，卡用 `"kind":"json"`。请勿改写核心清单。正式版 1.0.2 和 dev-20261221.3 不含本次规则。

沿用 [v1 钩子](MOD-RULES-V1.md) 的 `meta._hooks` 数组和条件绑定。安装预览与加载时会检查新增的费用豁免和关键词。跨区域特性沿用原有语法，依赖新结算方式的包须显式声明 `hooks-v2`，直接写底层修正或使用 Wasm 时也应声明。旧客户端可能忽略新字段。

## 1　按实际卡牌改变特性

把下列数组放在测试调查员的 `meta._hooks`。第一、二项使道具获得盟友特性、盟友获得道具特性。第三项让需要手部槽且当前有盟友特性的牌也可以进入盟友槽。

```json
[
  {"hook":"onResolveTraits","kind":"card","matcher":{"tag":"BasicCardMatch","contents":{"tag":"CardWithTrait","contents":"Item"}},"add":["Ally"]},
  {"hook":"onResolveTraits","kind":"card","matcher":{"tag":"BasicCardMatch","contents":{"tag":"CardWithTrait","contents":"Ally"}},"add":["Item"]},
  {"hook":"onCheckSlot","kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$id"},"from":"HandSlot","to":"AllySlot","card":{"tag":"CardWithTrait","contents":"Ally"}}
]
```

- `kind=card` 给每张命中的实体卡提供修正。限制区域或所有者时，在 `ExtendedCardMatches` 里把基本条件与 `InDeckOf`、`InHandOf`、`InDiscardOf` 或 `InPlayAreaOf` 组合。上例未限制所有者，会影响其他调查员。
- 增删使用 `add`、`remove`，同名冲突时移除优先。给卡发放特性或关键词修正时，目标匹配读取印刷层，避免互相授予时循环。随后按实际卡牌查询、检查换槽时读取修正后的结果。
- 要让盟友可放在多种非法术槽，用多条 `onCheckSlot`，逐条把 `from` 设为 `AllySlot`，`to` 设为允许的槽。换槽需已有槽位需求，不会给无槽牌凭空添加需求。
- 动态修正仅在游戏内应用。BuildQL、卡背组牌、印刷文字检索仍读取随版或包内的印刷资料，存档也不会改写原始卡表。

## 2　增删关键词与忽略显现

这是 `meta._hooks` 的一项。例子限定一个卡号，换成作者需要的卡牌匹配器。若效果只在声明卡生效期间有效，还须用条件或持续效果限定时间。声明和去重见 [declareCard](MOD-INVESTIGATOR-EXTENSIONS.md)。

```json
{
  "hook":"onResolveKeywords","kind":"card",
  "matcher":{"tag":"BasicCardMatch","contents":{"tag":"CardWithCardCode","contents":"01166"}},
  "remove":["Peril","Hidden","Surge"],"ignoreRevelation":true
}
```

| 参数 | 使用情景 |
| --- | --- |
| `add`、`remove` | 使用英文标识数组。相同关键词同时被添加与移除时，移除优先。 |
| `Hidden` 隐私 | 使用卡目标。检查打出、弃置、投入时还要考虑弱点、卡面特许及其他限制。移除隐私不会自动解除其他限制。 |
| `Peril` 险境 | 控制抽取遭遇卡及相关检定时其他调查员的参与限制。 |
| `Surge` 涌动 | 在结算卡牌时判断。`noSurge:true` 也能阻止涌动。 |
| `ignoreRevelation:true` | 明确忽略显现步骤。单独移除险境或涌动不会忽略显现。若要同时取消关键词和显现，建议像示例一样分别写明。 |

**抽到诡计时的隐私处理**。在显现前给普通诡计新增 `Hidden`，它会进入抽取者的手牌，跳过原显现。移除诡计印刷的 `Hidden` 后，核心跳过该显现并按忽略显现的路径处理，通常进入遭遇弃牌堆。显式 `ignoreRevelation` 优先于新增隐私。要影响这次抽取，请让匹配器在抽到时就能选中该牌。如果只选手牌中的牌，此时往往还选不到它。

简写接受核心无参数的关键词名，包括以上三项及 `Alert Relentless Aloof Doomed Elusive Fast Hunter Massive Myriad Retaliate Exceptional Permanent Veiled Customizable Advanced Replacement Partner Starting Predator`。带参数的关键词应通过 `_modifiers` 提供完整的 `AddKeyword` 或 `RemoveKeyword` 及参数。能匹配关键词与自动获得其所有专属规则有区别。特别是组牌、印刷费用和卡牌自身脚本不会因关键词名称而重写。新增名称拼错会在加载时提示位置。

## 3　按来源和费用类别豁免

在支援自身的 `meta._hooks` 中放入下一项。这样该支援发动能力时，额外费用中的「横置自身」和「弃置自身」可免付，基础费用照付。

```json
{
  "hook":"onWaiveCost","kind":"asset",
  "matcher":{"tag":"AssetWithId","contents":"$id"},
  "scope":"additional","costs":["exhaustSelf","discardSelf"]
}
```

| 字段 | 含义 |
| --- | --- |
| `matcher` | 必填 AssetMatcher，选择发动能力的支援。调查员给特定支援提供豁免时可用 `{"tag":"AssetIs","contents":"c:tinv:002"}`。 |
| `card` | 可选 CardMatcher，再筛选来源牌，默认 `{"tag":"AnyCard"}`。两个匹配器都命中才生效。 |
| `scope` | 静态规则必填。`base` 仅能力基础费用，`additional` 仅额外费用，`both` 两者都处理。 |
| `costs` | 静态规则必填。选择 `exhaustSelf`、`discardSelf` 之一或两项，不能空、重复或指定其他费用。 |

`exhaustSelf` 匹配直接指向自身的 `ExhaustCost`，以及 `ExhaustAssetCost` 中精确指向自身的 `AssetWithId`。`discardSelf` 匹配 `DiscardCost` 中从场上（`FromPlay`）弃置该支援自身的费用。需要选择任意支援、支付资源、花费行动、进行技能检定、弃手牌、操作其他卡的费用继续结算。费用豁免不会跳过效果步骤里的弃置或横置指令，也不会跳过独立的发动条件。

例如，某能力基础费用为横置自身和支付 1 资源，额外费用为弃置自身。用上例的 `additional` 时，支付 1 资源、横置并留场。把范围改为 `both` 时，只支付 1 资源，支援保持原有横置状态。已横置的支援也能免付自身横置费用，但不会因此重置。

基础费用写在 `_abilities[].type.cost`。要为支援自身能力增加额外费用，使用 `kind=asset`、`matcher={"tag":"AssetWithId","contents":"$id"}` 的 `_modifiers` 条目，向 `modifiers` 添加 `{"tag":"AdditionalCost","contents":{"tag":"ExhaustCost","contents":{"tag":"AssetTarget","contents":"$id"}}}`。用相同的目标写弃置自身时，费用为 `{"tag":"DiscardCost","contents":[{"tag":"FromPlay"},{"tag":"AssetTarget","contents":"$id"}]}`。多条豁免合并后，只删除符合范围和目标的费用项，保留剩余支付和后续能力。

## 4　与同包 Wasm 组合

使用 [hooks.c](../../sdk/hybrid/hooks.c) 的 slot 11，设置包根 `"wasm":"hooks.wasm"`，将下列条目写到测试调查员的 `meta._hooks`。未执行行动时免除指定支援能力的基础横置费用。执行行动后恢复横置要求。

```json
{
  "hook":"onWaiveCost","kind":"asset",
  "matcher":{"tag":"AssetIs","contents":"c:tinv:002"},
  "wasmCall":{"slot":11,"args":{"taken":"$actionsTaken"}}
}
```

仅动态规则可以省略整组 `scope`、`costs` 和 `card`。补上静态规则时，按 [AHJ1 模式 2](MOD-JSON-WASM.md) 追加动态结果。示例动态返回的修正为 `{"tag":"WaiveAbilityCost","contents":[{"tag":"AnyCard"},"base",["exhaustSelf"]]}`。Wasm 自行返回完整修正，静态条目的过滤条件不会代替动态返回值中的 CardMatcher。动态失败保留静态项。

## 验证与排错

[完整复验命令](COMMUNITY-CONTRIBUTING.md)

遇到 `meta._hooks[i]` 提示时先按从零开始的下标定位条目，再检查 `kind`、`matcher`、`scope` 和 `costs`。匹配器还要用目标牌与非目标牌各跑一次。对费用豁免，分别检查能力是否可选、费用是否实际支付、效果是否执行以及存读后的状态。
