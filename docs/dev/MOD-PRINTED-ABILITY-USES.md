# 共享支援牌面启动能力的使用标记

开发接口。使用 API 2，并在 `requiresFeatures` 中声明 `hooks-v1` 和 `hooks-v43`。运行时必须使用相应的客户端加载器及规则核心。只更新其中一端不足以启用。

## 写法

把钩子放在**提供标记的支援**的 `meta._hooks`。示例让重整中的本牌为控制者的其他支援提供充能。

~~~json
{
  "kind": "asset",
  "matcher": {
    "tag": "AssetMatches",
    "contents": [
      {
        "tag": "NotAsset",
        "contents": {
          "tag": "AssetWithId",
          "contents": "$id"
        }
      },
      {
        "tag": "AssetControlledBy",
        "contents": {
          "tag": "InvestigatorWithId",
          "contents": "$controller"
        }
      }
    ]
  },
  "if": [
    {
      "kind": "asset",
      "matcher": {
        "tag": "AssetMatches",
        "contents": [
          {
            "tag": "AssetWithId",
            "contents": "$id"
          },
          {
            "tag": "AssetReady"
          }
        ]
      }
    }
  ],
  "hook": "onSharePrintedUses",
  "useType": "Charge"
}
~~~

- `kind` 为 `asset`。`matcher` 选择接受标记的支援。`if` 仍按常驻修正的条件求值，例中的重整限制由作者声明。
- `useType` 可填 `Charge`、`Secret`、`Ammo`、`Supply` 或 `Evidence`。只支付同类型的标记。提供者须由实际付款人控制。要限定接受方也由本人控制，使用上面的匹配器。
- 仅限目标支援本身发动的行动、快速和反应能力。其基础费用须包含精确指定该支援的正数 `UseCost (AssetWithId …)`。支持复合费用、备选费用、标签及来自该支援的费用包装。两侧都有足够标记时由玩家选择。不会免除行动、资源、横置等其他成本。
- 不改变普通 `ProvidesUses`。本钩子不适用于额外费用、效果中的直接消耗、任意目标支付或代用其他牌上的能力。不会转移控制权或预先搬运标记。

## 试跑两张支援

[示例包](../../examples/hooks-v43/manifest.json)中，备用电池入场时有 2 个充能。便携发电机没有自带充能。两张支援由同一调查员控制且电池重整时，可发动两次发电机的快速能力。每次移去电池上的 1 个充能，获得 1 资源。电池上的充能用完后，发电机的这个能力就不能再发动。用同版[开发工具](../../devkit/README.md)验证加载和核心登记。实际操作与支付选择需要配套客户端。

## 同版补充 · 敌人弃置替代

敌人本身的常驻修正可以显式选择使用可取消的弃置窗口。此项只需声明 `hooks-v43`。下面的修正放入 `meta._modifiers`。

~~~json
{
  "kind": "enemy",
  "matcher": {
    "tag": "EnemyWithId",
    "contents": "$id"
  },
  "modifiers": [
    {
      "tag": "ScenarioModifier",
      "contents": "batchEnemyDiscard"
    }
  ]
}
~~~

在 `EnemyWouldBeDiscarded` 的 `When` 能力中先执行 `{"cancelBatch":true}`，再执行替代操作。仅声明修正不会让敌人免于弃置。取消时保留原实体，未取消则继续处理原来的离场、钥匙及弃置。没有声明修正的敌人继续使用原先的消息顺序，不为此额外消耗随机批次编号。
