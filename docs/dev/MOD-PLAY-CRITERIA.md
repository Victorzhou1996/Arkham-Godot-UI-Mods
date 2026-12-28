# 把打出条件写在卡牌上

要求你所在地点至少有 3 名调查员，人数包含你自己。把下面的条件合并进 JSON 事件卡自己的 `def`。包根用 `"api": 2`，在 `requiresFeatures` 数组中追加 `"hooks-v41"`。保留其他依赖和已有卡面字段。

```json
{
  "def": {
    "criteria": { "tag": "AtLeastInvestigatorsHere", "contents": 3 }
  }
}
```

`contents` 是正整数。引擎按打出者在当前游戏中的位置检查，同一手牌在人员移动后会重新判断。这个写法不依赖特定调查员或常驻支援。资源、行动、时机、禁止打出等其他限制仍然生效。

| 当前局面 | 这项条件能否通过 |
| --- | --- |
| 两人同地 | 否 |
| 三人同地 | 是 |
| 三人开局，两人同地、一人在别处 | 否 |
| 四人开局，打出者与另外两人在同一地点 | 是 |

`PlayerCountIs` 判断开局人数。要限制打出卡牌，请用 `def.criteria`。要限制已经在场的某项能力，请用该能力自己的 `meta._abilities[i].criteria`。投入技能卡另有规则。

## 和其他条件组合

例如同时要求本回合第一个行动，用 `Criteria` 将条件放进同一个数组。若已有打出条件，应把它也保留在这个数组内。不要写两个同名的 `criteria`。

```json
{
  "def": {
    "criteria": {
      "tag": "Criteria",
      "contents": [
        { "tag": "AtLeastInvestigatorsHere", "contents": 3 },
        { "tag": "FirstAction" }
      ]
    }
  }
}
```

## 通用人数判断

简写在加载时展开为下面的 `InvestigatorCount`。第一个参数是数值条件 `ValueMatcher`，第二个参数是调查员匹配器 `InvestigatorMatcher`。例如将 `GreaterThanOrEqualTo` 换为 `EqualTo` 可要求恰好 3 人。可替换调查员匹配器以统计符合其他要求的调查员。

```json
{
  "tag": "InvestigatorCount",
  "contents": [
    { "tag": "GreaterThanOrEqualTo", "contents": { "tag": "Static", "contents": 3 } },
    { "tag": "InvestigatorAt", "contents": {
      "tag": "LocationWithInvestigator", "contents": { "tag": "You" }
    } }
  ]
}
```

## 兼容旧开发核

已在 hooks-v40 开发核心对手牌事件实测下列 `def.criteria`。需要同地人数条件、还不能依赖 v41 的包可直接用这段。与上面的简写二选一。计数表达式在前，比较条件在后。此处只验证了上述开发核心，未确认 1.0.5 的实现。

```json
{
  "tag": "HasCalculation",
  "contents": [
    { "tag": "CountInvestigators", "contents": {
      "tag": "InvestigatorAt", "contents": {
        "tag": "LocationWithInvestigator", "contents": { "tag": "You" }
      }
    } },
    { "tag": "GreaterThanOrEqualTo", "contents": { "tag": "Static", "contents": 3 } }
  ]
}
```

## 本地验证

在仓库根目录使用配套的[前端与开发核心](../../devkit/README.md)运行 `python -B devkit/verify.py examples`。这一步验证加载和登记。在配套客户端用[测试事件](../../examples/hooks-v41/)开局，打出前应有至少 1 行动和 1 资源。三人同地可打出，结算后净增 2 资源。同局中有一名队友离开，只剩两人在这里时，不能打出。
