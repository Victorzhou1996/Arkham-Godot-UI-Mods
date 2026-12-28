# 支援卡的只读动态计数

Mod API 2 的 JSON 支援可在 `meta._modifiers` 中使用 `MetaModifier.contents.displayCounter`。缩略图显示图标和数字，悬停与详情显示标签和数字。计数取自当前玩家视图的支援实例。两张同名卡各自计算。

本仓库的开发工具可验证加载和核心登记。查看牌桌上的数字需要支持此字段的游戏客户端。

## 例子

把下列内容并入支援的 `meta`。示例读取支援已有的毁灭，显示为「抵扣」。把 `let` 的 `be` 改成你的规则表达式，即可显示计算后的额度。

```json
{
  "_modifiers": [
    {
      "kind": "asset",
      "matcher": {"tag": "AssetWithId", "contents": "$id"},
      "let": [
        {"name": "shown", "be": {"get": "token:Doom", "kind": "asset", "of": "$id"}}
      ],
      "modifiers": [
        {
          "tag": "MetaModifier",
          "contents": {
            "displayCounter": {
              "key": "aid.discount",
              "label": {"zh": "抵扣", "en": "Discount"},
              "value": "$shown",
              "icon": "doom",
              "hideZero": true
            }
          }
        }
      ]
    }
  ]
}
```

显示项不会创建标记，不触发放置或移除响应，不进入 `UsesAll`、支付、转移或毁灭统计。上例的原有毁灭仍照常计入规则。若要实际抵扣费用，还须单独提供对应的规则修正。无需在 `PlayerWindow` 或 `AskPlayer` 排队刷新。

## 字段

| 名称 | 约定 |
| --- | --- |
| `key` | 必填。每个实例内的稳定标识，1–64 个 ASCII 字母、数字或 `._:-`。建议以包名开头。 |
| `label` | 必填。短纯文本、`{"zh":"抵扣","en":"Discount"}` 或 `"$mod.包名.键"`。语言对象可只给一种语言。文本最多 48 个 UTF-16 单元，不接受方括号、控制字符或换行。 |
| `value` | 必填。32 位有符号整数，或如 `"$shown"` 的变量。请用 `let` 先完成计算。 |
| `icon` | 默认 `resource`。还可用 `doom`、`clue`、`health`、`horror`、`ammo`、`charge`、`secret`、`supply`、`evidence`。不接受图片路径。 |
| `hideZero` | 布尔值，默认 `true`。设为 `false` 时显示 0。负数照常显示。 |

例如 `"$mod.tinv.credit"` 引用包 `tinv` 内 `text.json` 的 `credit`。包名与键段使用与 `key` 相同的字符集，整条引用最多 128 个字符。翻译缺失或非法时回退到计数的 `key`。

每条修正提供一个对象。多个计数请分别声明修正，按当前视图顺序最多显示四个不同的键。同一键取第一条可见的有效值，不叠加。静态字段错误在加载时指出位置。运行时遇到未绑定变量、无效值或未知字段会跳过该项，其他 `MetaModifier` 数据保持原义。

## 可见性与兼容

- 在当前座位视图中，仅对有明确卡号、`visible=true` 且正显示对应牌面的场上支援读取计数。包括玩家区、威胁区、地点和常见附着位置。私有区、普通卡背、入梦及气牌代理、离场实例和按卡号打开的卡库页面不展示。
- 公开支援上的计数也会公开。避免把仅持有者可知的手牌等信息编码进公开修正。此功能只控制显示，不改变联机传输内容。
- 本显示项沿用核心现有的 `MetaModifier`，无需单独声明新特性。使用其他新表达式时仍需满足相应门槛。例如读取密谋的 `effectiveDoom`、`nonAgendaDoom`、`positiveDoom` 需要声明 `requiresFeatures: ["hooks-v28"]` 并使用支持该版本的核心。旧客户端忽略显示项时，卡牌结算不依赖这个数字。
