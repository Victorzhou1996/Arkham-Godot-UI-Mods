# 开发版 Mod 调查员接口

本页记录 12 月 21 日开发版改动。正式版 1.0.2 不包含这些新增写法。加载器在计算规则指纹前展开简写，联机双方应使用相同的开发版、卡表和 Mod。旧客户端可能忽略新字段。

## 四项独立免疫

只在 JSON 调查员的 `meta` 中设置，值必须为布尔值。下面示例全部开启，实际用到哪项就写哪项。省略或填 `false` 不提供对应免疫。

```json
{
  "meta": {
    "immuneMentalTrauma": true,
    "immuneInsanity": true,
    "immunePhysicalTrauma": true,
    "immuneDeath": true
  }
}
```

| 字段 | 开启后的范围 |
|---|---|
| `immuneMentalTrauma` | 防止新增精神创伤，包括因恐惧被击败产生的创伤 |
| `immuneInsanity` | 阻止直接发疯和精神创伤达到上限导致的发疯 |
| `immunePhysicalTrauma` | 防止新增肉体创伤，包括因伤害被击败产生的创伤 |
| `immuneDeath` | 阻止直接阵亡和肉体创伤达到上限导致的阵亡 |

免疫创伤不自动免疫直接发疯或阵亡。免疫发疯和阵亡也不阻止创伤累积。这些开关不改变普通伤害、恐惧和击败。两种击败条件同时满足时，免疫的创伤不列入待承受选项。设置创伤的消息不能提高免疫项，已有创伤可正常治疗。四项开关需要开发核心的新 DLL，请使用对应的开发版。

## 按印刷卡文匹配

在 JSON 卡的 `meta` 内需要普通卡牌匹配器的位置写 `{"printedTextContains":"获得3资源"}`。例如下面的条件筛选本人手中符合文字的牌。

```json
{
  "kind": "card",
  "matcher": {
    "tag": "ExtendedCardMatches",
    "contents": [
      {"tag":"InHandOf","contents":{"tag":"InvestigatorWithId","contents":"$iid"}},
      {"tag":"BasicCardMatch","contents":{"printedTextContains":"获得3资源"}}
    ]
  }
}
```

加载时在基础卡表和本包所有卡的 `front` 中分别检索 `text`、`real_text`、`back_text`、`real_back_text`。按字面子串匹配，英文忽略大小写，保留标点和标记。按卡号排序后交给核心，局内再根据实际区域判断。排除其他 Mod 的卡文、临时增删的文字和风味文字。不能直接放入组牌规则 `deck_options`。

## 操控使魔支援

以下片段放在 JSON 支援的 `meta` 里。每个能力默认每位玩家每轮一次，可用 `limit` 覆盖。仅控制者可用，额外的 `criteria` 会与内置条件同时判断。

```json
{
  "_abilities": [
    {"servitorAction":"Move"},
    {"servitorAction":"Investigate"}
  ]
}
```

移动时选择这张支援所在地点的已揭示相连地点。调查时以支援所在地点为目标，使用控制者的检定。调查员本人不跟随移动。提供 `steps` 可以自定义行动内容，`Fight` 和 `Evade` 必须提供步骤，目标、技能值及敌人限制由作者填写。各能力独立计次，不自动共享行动池。

## 载具上下车与行驶

载具支援应先放在地点（`AtLocation`）。以下示例中上下车共用每轮一次的限制，行驶本身为免费快速能力。作者应按自己的卡面指定行驶费用和次数。

```json
{
  "_abilities": [
    {"vehicleAccess":true},
    {
      "type":{"tag":"FastAbility'","cost":{"tag":"Free"},"actions":[]},
      "vehicleMove":{}
    }
  ]
}
```

只有同地点且可进入该载具的调查员可上车，只有本车乘客可下车或行驶。目的地限已揭示相连地点，可在 `vehicleMove.matcher` 加地点条件。行驶时依次为乘客发出离开、移动、进入相关窗口。乘客留在车内，下车落在新地点。已验证单人乘车移动反应，多乘客同时响应的先后顺序尚未与官方载具对照。

## 从指定列表声明卡牌

在 `steps` 中加入以下一步。每个包、每位调查员、每个 `key` 单独记忆已选卡号。相同列表共享同一 `key` 时可跨能力排除已选项。记录随本局存档保留，全部选完后跳过这一步。

```json
{
  "declareCard": {
    "key": "named",
    "options": [
      {"code":"01088","label":"应急物品","steps":[]},
      {"code":"01089","label":"胆识","steps":[]}
    ]
  }
}
```

每项 `steps` 中可使用 `$declaredCardCode`。同一组内卡号必须唯一，作者应统一采用不带前缀 c 的卡号。此接口提供候选项、选择和去重，后续忽略显现、移除关键词等效果仍需分别编写。
