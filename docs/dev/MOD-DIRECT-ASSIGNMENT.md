# 直接伤害和直接恐惧的分配

开发工具 devkit-20261228.3 引入 hooks-v44。主清单使用 `"api": 2`，并在 `requiresFeatures` 数组中显式列出 `"hooks-v44"`。请一起使用同版加载器和规则核心。旧版工具无法识别这两个修正。

[安全绳完整示例](../../examples/hooks-v44/manifest.json)让支援的控制者可把直接伤害或直接恐惧分配给同地的其他调查员。下面是该卡的 `meta`。

```json
{
  "_modifiers": [
    {
      "kind": "investigator",
      "matcher": {
        "tag": "InvestigatorWithId",
        "contents": "$controller"
      },
      "each": {
        "kind": "investigator",
        "matcher": {
          "tag": "InvestigatorMatches",
          "contents": [
            {
              "tag": "NotInvestigator",
              "contents": {
                "tag": "InvestigatorWithId",
                "contents": "$controller"
              }
            },
            {
              "tag": "InvestigatorAt",
              "contents": {
                "tag": "LocationWithInvestigator",
                "contents": {
                  "tag": "InvestigatorWithId",
                  "contents": "$controller"
                }
              }
            }
          ]
        }
      },
      "modifiers": [
        {
          "tag": "ScenarioModifierValue",
          "contents": [
            "assignDirectDamageToInvestigator",
            "$each"
          ]
        },
        {
          "tag": "ScenarioModifierValue",
          "contents": [
            "assignDirectHorrorToInvestigator",
            "$each"
          ]
        }
      ]
    }
  ]
}
```

## 如何指定接收者

1. 外层 matcher 选原本要承受伤害或恐惧的调查员。本例用 `$controller` 选出控制这张支援的人。
2. each 查询符合条件的其他调查员。每次将一个调查员 ID 绑定到 `$each`。本例排除自己，并要求在同一地点。
3. 两个 ScenarioModifierValue 分别把这个 ID 加入相应类型的可选接收者。原调查员仍可自己承受。目标范围、位置和是否需要支援处于准备状态由修正的条件决定。

| 需要的效果 | 保留的键 |
| --- | --- |
| 仅直接伤害 | `assignDirectDamageToInvestigator` |
| 仅直接恐惧 | `assignDirectHorrorToInvestigator` |
| 两项都允许 | 如示例所写，分别保留两条 |

第二个参数须为非空的调查员 ID 或能解析成 ID 的绑定。请勿传入姓名、目标对象或玩家编号。未声明特性、核心不支持、参数数目错误或空 ID 会在加载时被拒绝。

## 核对效果

- 先让两名调查员站在同一地点，分别分配直接伤害和直接恐惧。检查接收者选项和实际放置的标记。在选择时保存，读取后应能继续分配。
- 去掉一个修正后，只有保留的类型会增加接收者。分开站位后本示例不再提供另一人作为接收者。
- 重复 ID 会合并。原调查员本人、已离场、缺少相应数值、没有剩余容量或免疫对应类型的调查员不会被这两条修正额外加入。
- 普通伤害、普通恐惧、创伤和已放置的标记沿用原规则。该接口只扩展直接分配时的选项。直接放置标记的效果仍按原效果处理。
