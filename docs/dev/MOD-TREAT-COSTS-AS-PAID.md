# 视为已支付

仅限支持 `hooks-v40` 的开发版客户端和规则核心。以下示例给 JSON 调查员本人提供可选的费用替代。普通支付与替代支付共用原卡效果，Mod 不需要重写目标卡的能力。

## 调查员写法

包根保留 `"api":2` 和 `"dev":true`，在 `requiresFeatures` 中追加 `"hooks-v40"`。简写还使用既有的 `hooks-v1`。将下列字段合并进调查员的 `meta`，保留调查员属性和其他钩子。

```json
{
  "_hooks": [
    {
      "hook": "onTreatCostsAsPaid",
      "kind": "investigator",
      "matcher": { "tag": "InvestigatorWithId", "contents": "$id" }
    }
  ],
  "_elderSign": 0,
  "_elderSignSteps": [
    { "grantTreatCostsAsPaid": 1 }
  ]
}
```

- `_hooks` 提供每名调查员每轮一次的选择。能力与打出卡牌共用这个次数，重复提供相同修正不会增加次数。
- `_elderSign` 给远古印记的数值为 +0。将追加次数写在 `_elderSignSteps`，远古印记结算时就生效，无需检定成功。
- `grantTreatCostsAsPaid` 是独立步骤，参数为 1 至 100 的整数。每次增加当前调查员本轮的可用次数，重复结算可以叠加。它本身不授予替代能力。剩余次数在本轮结束时失效。
- 简写要求调查员自身的 `InvestigatorWithId` 和 `$id`。不能传入 `scope`、`costs` 或自定义排除表。已有的 [onWaiveCost](MOD-RULES-V2.md) 适合只豁免某个支援的横置或弃置费用。

若直接写 `_modifiers`，上例的 `_hooks` 数组可以换成下列字段，二选一。不要给修正添加 `contents`。

```json
{
  "_modifiers": [
    {
      "kind": "investigator",
      "matcher": { "tag": "InvestigatorWithId", "contents": "$id" },
      "modifiers": [{ "tag": "TreatCostsAsPaid" }]
    }
  ]
}
```

## 支付与次数

| 情形 | 处理 |
| --- | --- |
| 带费用的强制、反应、免费触发或行动能力，以及打出手牌 | 检查本次的基础和额外费用。出现可替代的费用时提供选择。 |
| 行动、资源、线索、移出游戏（`RemoveCost`） | 必须实际支付。没有这些支付能力时，不会因为有本接口而满足条件。 |
| 横置、弃置、花费充能、承受恐惧等 | 选“视为已支付”时保留费用记录，跳过对应费用的实际状态变化。单次支付包含多项替代时合计只消耗一次。 |
| 选择“正常支付” | 按原规则处理，不消耗本轮次数。仅有上述必须实际支付的费用时不额外提问。 |
| 普通支付不可行 | 在可替代时提供“取消”。取消后不应扣除费用或占用次数。 |
| 实际效果、目标和时机 | 保留原卡的使用条件。效果中要求做的事仍要做。没有费用的强制效果、不属于打出或发动能力的普通操作不消耗次数。 |

卡文中的“移除”按 `RemoveCost`（移出游戏）处理。放逐（`ExileCost`）和弃置都可替代。选择敌人、牌或特性等目标步骤仍须执行。请按核心实际构造器区分，勿按卡面关键词自行过滤。

## 来源与额外费用

检查的是发动能力或打出卡牌的调查员。支援已经在场时仍适用，也可用于地点、密谋（agenda）、场景（act）和遭遇牌中的诡计、敌人所提供的能力。调查员的 `onTreatCostsAsPaid` 仍用 `hooks-v40`，无需为每张来源牌重复声明。要使用以下新字段，请在相应卡包的 `requiresFeatures` 中追加 `hooks-v41`。

可在 `meta._abilities` 数组中这样写一项能力。基础费用是 1 资源，额外费用为承受 1 恐惧，效果按支付记录中的恐惧数获得资源。正常支付时承受 1 恐惧，选择替代时不受恐惧。两种情况下都先支付 1 资源，随后读取到 1 并获得 1 资源。

```json
{
  "type": { "tag": "FastAbility'", "actions": [], "cost": { "tag": "ResourceCost", "contents": 1 } },
  "additionalCosts": [
    { "tag": "HorrorCost", "contents": ["$source", { "tag": "YouTarget" }, 1] }
  ],
  "steps": [
    { "let": "n", "be": { "apply": "horrorPaid", "to": "$payment" } },
    { "push": { "tag": "TakeResources", "contents": ["$iid", "$n", "$source", false] } }
  ]
}
```

- `additionalCosts` 与 `type` 同层，填 Cost 对象数组。可省略或传空数组，不能传 null。每个条目都会参与本次发动的支付。
- 对于类似“横置这张支援以发动能力”的写法，把 `{"tag":"ExhaustCost","contents":{"tag":"AssetTarget","contents":"$id"}}` 写进 `type.cost` 或 `additionalCosts`。一次横置费用只写一个位置。若把横置写成 `steps` 中的效果，替代费用后依旧会横置。
- 遭遇牌的显现、推进密谋或场景时的指示、投入技能牌及任意强制结算不会仅因卡的来源而获得费用替代。先确认文本描述的是打出或发动的费用。若要限制何时能打出，见[卡牌打出条件](MOD-PLAY-CRITERIA.md)。

## 在能力中读取支付结果

例如原版手电筒（01087）的调查能力需要花费 1 行动与 1 补给。使用替代后，仍然花费 1 行动，保留补给，正常进行调查并降低隐藏值。

若某项费用是横置自身，支付后的能力步骤可以读取已横置的目标数，即便这次支援实际仍是准备状态。

```json
[
  {"let": "n", "be": {"count": {"apply": "exhausted", "to": "$payment"}}},
  {"push": {"tag": "TakeResources", "contents": ["$iid", "$n", "$source", false]}}
]
```

同理，固定花费 1 充能可以用 `{"apply":"usesPaid","to":"$payment"}` 读取 1。未实际改变状态的费用不会制造相应的横置、弃置、受伤等游戏事件。能从费用确定的对象和数量会保留原生记录。对无法从费用确定具体对象或数量的情况，核心保留被替代的费用信息，不凭空选择某张手牌或生成任意数值。依赖具体对象或可变数量的卡仍需逐卡复验。

不要手写内部的 `AsPaidCost` 或 `TreatCostsAllowance`。加载器会报告相关路径。依赖此能力的包必须显式声明 `hooks-v40`，旧核心不能静默跳过该规则。

## 本地验证

在仓库根目录使用配套的[前端与开发核心](../../devkit/README.md)运行 `python -B devkit/verify.py examples`。这一步验证加载和登记。在配套客户端检查费用、支付记录与次数时，可让同一名调查员分别正常支付和替代横置费用，核对支援状态，并在另一张牌上检查剩余次数。
