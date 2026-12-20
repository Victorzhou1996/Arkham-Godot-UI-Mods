# JSON 卡语言（接口 2）

从 1.0.0 起，规则核心自带一套「用 JSON 写卡」的语言。卡的规则不再是脚本回答几条固定指令，而是一段交给规则核心直接执行的 JSON：
它能说的东西和核心里用 Haskell 写的官方卡几乎一样多——能力、时机、费用、条件、修正、技能检定、选择、搜索牌库、战役日志……
所以**做新卡、新剧本先用 JSON**；JSON 实在说不出来的，再用 C 写成 wasm（见 [wasm.md](wasm.md)）。

两个完整的例子（都在本仓库）：

| 例子 | 看什么 |
|---|---|
| [`mods/scenarios/slh-the-legend-of-sleepy-hollow/`](../mods/scenarios/slh-the-legend-of-sleepy-hollow/) | 整个剧本：地点、敌人、诡计、场景、密谋、混沌标记、结局 |
| [`mods/cards/pod-power-of-the-dreamlands/`](../mods/cards/pod-power-of-the-dreamlands/) | 27 张玩家卡（支援、事件、技能），含入梦；游戏自带的就是这个包 |

两个包都是用 Python 生成 `manifest.json` 的（`logic*.py` 里一张卡一段）。手写 JSON 也行，但卡一多，用脚本拼会省很多事、少很多错。

> 规则核心基于开源的 [ArkhamHorror](https://github.com/halogenandtoast/ArkhamHorror) 引擎。下文所有 `{"tag": …}` 都是那个引擎里 Haskell 类型的构造器名
> （匹配器 `Arkham.Matcher`、消息 `Arkham.Message`、修正 `Arkham.Modifier`、费用 `Arkham.Cost`、时机 `Arkham.Matcher.Window` 等），
> 查不到某个写法时去那里搜构造器名，或者在两个例子里找一张效果相近的卡照抄。

---

## 1. 一张 JSON 卡在 manifest 里的样子

```json
{
  "api": 2,
  "cards": [
    {
      "code": ":pod:14013",
      "kind": "json",
      "type": "asset",
      "name": "Somnium Shotcaster",
      "def":  { "cardTraits": ["Item", "Weapon", "Firearm", "Dreamlands"], "classSymbols": ["Guardian"], "level": 4,
                "skills": [{"tag": "SkillIcon", "contents": "SkillCombat"}], "slots": ["HandSlot"],
                "uses": {"type": "Ammo", "amount": {"tag": "Fixed", "contents": 4}} },
      "meta": { "dreaming": 2, "_abilities": [ … ] },
      "front":   { … 界面显示，同接口 1 … },
      "catalog": { … 组牌目录，同接口 1，记得写 "encounter_code": null … },
      "art": "art/14013.webp"
    }
  ]
}
```

| 字段 | 说明 |
|---|---|
| `code` | 卡号 `:前缀:编号`，同接口 1。**在规则 JSON 里引用卡号时前面加 `c`**：`"c:pod:14013"` |
| `kind` | 写 `"json"` |
| `type` | `asset` `event` `skill` `enemy` `treachery` `location` `act` `agenda` `story` `encounterasset`（剧本里的故事支援）、`investigator`（1.0.1 起，§11） |
| `name` | 英文卡名（字符串）。有副标题、或者名字要写成对象时，在 `def.name` 里写 `{"title": …, "subtitle": …}` |
| `def` | 卡面上印的东西：特性、职阶、等级、费用、图标、槽位、使用次数、关键词、敌人数值、地点连接……（§2） |
| `meta` | 卡的规则：能力、打出效果、修正、监听的消息……（§3） |
| `front` / `catalog` / `art` / `artBack` / `fx` | 界面、组牌、卡图、动效，和接口 1 一样，见 [manifest.md](manifest.md) |

`def` 和 `meta` 交给规则核心；`front`、`catalog`、卡图、`text.json` 只给界面用，改它们**不影响存档**（见 [manifest.md](manifest.md) §6）。

---

## 2. `def`：卡面数据

字段名就是引擎 `CardDef` 的字段名去掉 `cd` 前缀、首字母小写。常用的：

| 字段 | 例 | 说明 |
|---|---|---|
| `cardTraits` | `["Item", "Weapon"]` | 特性，英文官方写法 |
| `classSymbols` | `["Guardian"]` | 职阶：`Guardian` `Seeker` `Rogue` `Mystic` `Survivor` `Neutral` `Mythos` |
| `level` | `0` | 等级 |
| `cost` | `{"tag": "StaticCost", "contents": 2}` | 费用（X 费、无费用的写法见例子） |
| `skills` | `[{"tag": "SkillIcon", "contents": "SkillCombat"}]` | 技能图标，一个图标一项；万能是 `{"tag": "WildIcon"}` |
| `slots` | `["HandSlot", "HandSlot"]` | `HandSlot` `ArcaneSlot` `AccessorySlot` `BodySlot` `AllySlot` `TarotSlot` `HeadSlot` |
| `uses` | `{"type": "Ammo", "amount": {"tag": "Fixed", "contents": 4}}` | 使用次数（子弹、充能、补给……） |
| `unique` / `permanent` / `keywords` | `true` / `true` / `[{"tag": "Permanent"}]` | 独特、永久、关键词（涌动、猎手、反击、警戒……） |
| `fastWindow` | `{"tag": "AnyWindow"}` | 快速，以及什么时候能打出 |
| `criteria` | | 打出条件（「只有……时才能打出」） |
| `actions` | `["Fight"]` | 这张事件的打出算什么行动 |
| `limits` / `deckRestrictions` | | 「每个 X 限一张」、每副牌限几张 |
| `outOfPlayEffects` / `playableFromDiscard` | `["InHandEffect"]` / `true` | 在手牌里也生效、能从弃牌堆打出 |
| **敌人** `fight` `health` `evade` `healthDamage` `sanityDamage` | `{"tag": "Static", "contents": 3}`、`{"tag": "PerPlayer", "contents": 2}` | 敌人数值；`PerPlayer` 是「每位调查员」 |
| **地点** `revealedName` `revealedCardTraits` `doubleSided` `locationSymbol` `locationRevealedSymbol` `locationConnections` `locationRevealedConnections` | `"Square"`、`["T"]` | 地点的两面、符号和连接 |
| **遭遇卡** `encounterSet` `encounterSetQuantity` `victoryPoints` | `"slh"`、`3`、`1` | 遭遇组、张数、胜利点 |
| **场景/密谋** `stage` | `1` | 第几幕 |

---

## 3. `meta`：卡的规则

### 3.1 规则键

| 键 | 什么时候跑 | 内容 |
|---|---|---|
| `_abilities` | 卡上的能力 | 数组，每项一条能力（§4） |
| `_onPlay` | 事件卡打出时 | 步骤（§5） |
| `_onRevelation` | 遭遇卡揭示时 | 步骤；`_revelationPlacement` 说它揭示后放哪（威胁区、附属到地点……） |
| `_onAdvance` | 场景、密谋推进时 | 步骤 |
| `_modifiers` | 卡在场时一直生效的修正 | 数组：`{"kind": "investigator", "matcher": …, "modifiers": [ … ]}`，`kind` 是给谁（`investigator` `enemy` `location` `asset` `card`…）；可以先 `let` 算出值再代进去 |
| `_handlers` | 监听一条发给这张卡的消息 | 数组：`{"on": "PassedSkillTest", "requires": [["$3", {"tag": "SkillTarget", "contents": "$id"}]], "steps": [ … ]}`，`requires` 要求消息的第几个字段等于什么 |

### 3.2 数值键（按卡型）

| 键 | 卡型 | 例 |
|---|---|---|
| `health` / `sanity` | 盟友等支援 | `3` / `2` |
| `dreaming` | 玩家卡 | `2`：梦境2（§7） |
| `shroud` / `revealClues` | 地点 | `3` / `{"tag": "PerPlayer", "contents": 1}` |
| `prey` | 敌人 | `{"tag": "Prey", "contents": {"tag": "InvestigatorWithLowestSkill", …}}` |
| `stage` / `doom` / `keepLocationDoom` / `advanceDeck` | 密谋 | 毁灭阈值 `{"tag": "Static", "contents": 5}` |
| `advanceCost` / `stage` | 场景 | `{"tag": "GroupClueCost", "contents": [{"tag": "PerPlayer", "contents": 3}, …]}` |

---

## 4. 能力（`_abilities` 的每一项）

```json
{
  "type": {"tag": "ActionAbility", "actions": ["Fight"], "skillTypes": null,
           "cost": {"tag": "Costs", "contents": [{"tag": "ActionCost", "contents": 1},
                                                  {"tag": "UseCost", "contents": [{"tag": "AssetWithId", "contents": "$id"}, "Ammo", 1]}]}},
  "criteria": {"tag": "Criteria", "contents": [{"tag": "ControlsThis"}]},
  "triggersSkillTest": true,
  "tooltip": "$mod.pod.tooltips.shotcasterFight",
  "steps": [{"fight": {"modifiers": [{"tag": "SkillModifier", "skillType": "SkillCombat", "value": 2},
                                      {"tag": "DamageDealt", "contents": 1}]}}]
}
```

| 键 | 必填 | 说明 |
|---|---|---|
| `type` | 是 | `ActionAbility`（[action]）、`FastAbility`（[fast]）、`ReactionAbility`（[reaction]，带 `window`）、`ForcedAbility`（强制）……及其费用 `cost` |
| `steps` | 是 | 能力结算时跑的步骤（§5） |
| `criteria` | 否 | 能用的条件（「你控制这张卡」「有能攻击的敌人」……） |
| `limit` | 否 | 「每轮限一次」之类 |
| `tooltip` | 否 | 按钮文字，写成 `$mod.<包名>.<键>`，文字放在包的 `text.json` |
| `zone` | 否 | 卡在哪儿时能力生效：`hand` `discard` `search` `topOfDeck`；不写 = 在场 |
| `proxy` | 否 | 把能力借给别处（「受害者所在的地点获得『闹鬼——……』」） |
| `noAttacksOfOpportunity` | 否 | 不引发借机攻击；`true` 或一个敌人匹配器 |
| `index` | 否 | 用引擎自带的能力编号（比如地点的撤离） |
| `triggersSkillTest` | 否 | 这条能力会做技能检定（界面和「不能做技能检定」类效果看它） |

---

## 5. 步骤

步骤是一个数组，**按顺序**跑；每步是一个对象，用第一个认得的键决定它是什么。`query`、`let`、`random` 会绑定一个名字，后面的步骤能用 `$名字` 引用它。

### 5.1 控制和取值

| 步骤 | 例 | 说明 |
|---|---|---|
| `query` | `{"query": {"kind": "enemy", "matcher": {"tag": "AnyEnemy"}}, "mode": "first", "bind": "e"}` | 跑一个匹配器，结果绑到 `$e`；`mode`：`first` `count` `random` |
| `let` | `{"let": "n", "be": {"add": [1, "$x"]}}` | 算一个表达式（§6）绑到 `$n` |
| `random` | | 随机取一个 |
| `if` | `{"if": 条件, "then": [ … ], "else": [ … ]}` | 条件可以是匹配器（找到东西就成立）、`criteria`、`{"source", "matches"}`、`eq` `ne` `lt` `lte` `gt` `gte` |
| `when` | `{"when": 条件, "then": [ … ]}` | 没有 else 的 if |
| `case` | `{"case": [ … ], "else": [ … ]}` | 第一个成立的分支 |
| `forEach` | `{"forEach": {"query": …, "bind": "x", "steps": [ … ]}}` | 对找到的每一个跑一遍；`over` 走已经绑定的列表 |
| `repeat` | | 重复几次 |
| `choose` | `{"choose": {"options": [{"label": …, "steps": [ … ]}, …]}}` | 让玩家在几个选项里选 |
| `chooseFrom` | `{"chooseFrom": {"query": …, "bind": "e", "steps": [ … ]}}` | 从匹配器找到的东西里选一个 |
| `request` / `distribute` | | 让玩家选数量、把数量分给几个对象 |
| `call` | | 调用卡里别处写好的一段步骤 |
| `push` | `{"push": 消息}` | 直接发一条引擎消息（伤害、恐惧、资源、移动……什么都能发） |

### 5.2 常用动作

| 步骤 | 说明 |
|---|---|
| `fight` `investigate` `evade` `parley` `test` | 发起攻击 / 调查 / 躲避 / 谈判 / 一次普通检定；可带 `modifiers`、`onSuccess`、`onFailure`、`onReveal`（揭示某种标记时）；检定编号绑到 `$sid` |
| `withSkillTest` | 对正在进行的检定做事 |
| `attack` | 敌人攻击调查员 |
| `draw` | 抽牌，张数可以是表达式 |
| `search` | 搜索牌库（顶 X 张、整副、手牌、弃牌堆），找到后抽、打出、放回…… |
| `playCard` | 从手牌打出一张卡（付费，可以减费） |
| `discover` | 发现线索（这里或指定地点） |
| `place` | 把卡放到某处：附属、放进威胁区…… |
| `discardCard` / `ready` | 弃一张卡 / 重置一张卡 |
| `takeAction` | 立刻执行一个行动 |
| `useAbility` / `activateAbility` / `repeatAbilities` | 结算本卡的另一条能力 / 让玩家用某条能力（可改费用） |
| `modify` / `windowModifier` | 加修正；`windowModifier` 是「到某个时机前」（「直到你下回合开始」） |
| `reduceCost` | 正在打出的那张卡费用 −n |
| `record` | 写战役日志：标记、计数、划掉条目 |
| `gather` / `setAside` / `seal` | 把遭遇组的卡洗进牌堆 / 把卡放到场外 / 封印混沌标记 |
| `chaosTokenEffect` | 改一枚混沌标记（「把这枚标记改为 −4」） |
| `cancelBatch` / `cancelEnemyDefeat` | 「改为……」：取消将要发生的事 / 取消敌人被击败 |
| `enemyMoveTo` | 让敌人移动到某地点 |
| `withLocationOf` | 取某人所在的地点 |
| `customize` / `skillTestOption` / `notifyResult` | 可定制卡打勾 / 检定里的额外选项 / 给玩家显示结果 |

### 5.3 入梦（1.0.0 新加）

| 步骤 | 说明 |
|---|---|
| `{"dream": {"card"?, "cardId"?, "iid"?, "amount"?, "reduce"?, "ignoreLimit"?}}` | 让一张卡入梦：背面朝上放进 iid 的区域，放 amount 个梦境标记。默认是本卡、卡面的梦境值；`reduce` 再减；到上限就不做（`ignoreLimit` 不查上限） |
| `{"removeDream": {"from": 支援, "amount"?: 1}}` | 移除入梦中的卡牌上的梦境标记，移光就翻开 |
| `{"moveDream": {"from", "to"?, "as"?, "toResources"?, "amount"?}}` | 把梦境标记移到另一张入梦中的卡牌；`as` 变成别的标记放上去；`toResources` 变成某人的资源；`amount` 可写 `"all"` |
| `{"placeDream": {"on": 支援, "amount"?: 1, "fromResources"?: true}}` | 放梦境标记，默认从供应堆拿；`fromResources` 是花你的资源 |
| `{"flipFacedown": {"asset": 支援, "dreams": n}}` | 把一张支援翻至背面朝上，放 n 个梦境标记 |
| `{"playDreaming": {"card"?, "cardId"?}}` | 直接打出一张入梦中的卡牌（不等梦境、不付费用） |

---

## 6. 表达式

`let`、数量、条件里能写表达式。不是下面这些运算的 JSON 就是字面值（里面的 `$名字` 会先换掉）。

| 类 | 运算 |
|---|---|
| 算术 | `add` `subtract` `multiply` `divide` `max` `min` `sum` `count` |
| 比较 | `eq` `ne` `gt` `lt` `gte` `lte` `in` `notIn` |
| 列表 | `get` / `map`（取属性，可对整个列表）、`filter`（可带 `by`）、`first` `take` `unique` `concat` `reverse` `replicate` |
| 查局面 | `query`（同查询步骤）、`field`（读 JSON 字段）、`fetchCard`、`recordSet` `recordCount`（战役日志） |
| 当前检定 | `{"skillTest": "margin"}`，还有 `difficulty` `action` `investigator` `committedCards` `target` `source` `skills` `revealedTokens` `matchingIcons` |
| 刚付的费用 | `resourcesPaid` `cluesPaid` `actionsPaid` `usesPaid` `damagePaid` `horrorPaid` `cardsDiscarded` `chosenCard` `chosenEnemy` `exhausted` `removed` `sealedTokens` …… |
| 卡的属性（`get` 的参数） | `name` `cardCode` `cardType` `level` `cost` `printedCost` `traits` `class` `icons` `keywords` `owner` `subType` |

例：「你所在地点每有 1 个毁灭标记 +1」

```json
{"let": "n", "be": {"add": [1, {"query": {"kind": "location", "matcher": {"tag": "LocationWithDoom", "contents": {"tag": "GreaterThan", "contents": {"tag": "Static", "contents": 0}}}}, "mode": "count"}]}}
```

---

## 7. 引用值（`$名字`）

JSON 写在卡出现之前，不知道自己的实体编号，所以用 `$名字` 引用，结算前会被换成真值：

| 名字 | 是什么 |
|---|---|
| `$id` | 本卡的实体编号（支援的 AssetId、敌人的 EnemyId……） |
| `$cardId` / `$cardCode` | 本卡的卡牌编号 / 卡号 |
| `$controller` `$owner` `$placement` … | 本卡实体自己的字段（引擎把卡的状态整个绑进来） |
| `$iid` | 用这条能力（打出这张卡）的调查员。**步骤里的「你」用 `{"tag": "InvestigatorWithId", "contents": "$iid"}`**；`{"tag": "You"}` 在步骤里是「当前行动的调查员」，不一定是你 |
| `$source` / `$target` | 来源 / 目标 |
| `$payment` | 这条能力的费用付了什么 |
| `$window` / `$w0` `$w1` … | 触发这条能力的时机，和它的各个字段（比如打出窗口里 `$w1` 是正在打出的卡） |
| `$message` / `$0` `$1` … | `_handlers` 收到的消息，和它的各个字段 |
| `$sid` | 检定步骤刚发起的检定 |
| `$e`、`$n` …… | 前面 `query` / `let` / `chooseFrom` 绑定的 |

## 8. 文字

卡面文字写在 `front`（同接口 1）。规则里要显示给玩家的字（按钮、选项、提示）写成 `"$mod.<包名>.<键>"`，
中英文放在包根目录的 `text.json`：

```json
{ "tooltips": { "shotcasterFight": { "zh": "花费1子弹：攻击，+2[combat]，伤害+1", "en": "Spend 1 ammo: Fight, +2 [combat], +1 damage" } } }
```

`text.json` 只给界面，不算指纹。

## 9. 入梦（梦境X）

卡的 `meta` 写 `"dreaming": X`，这张卡就是「梦境X」：不能付资源打出，手牌里会多一个「入梦」按钮
（按钮文字取 `text.json` 的 `dreamAction`）。入梦、每回合移除梦境标记、移光后翻开（支援入场、事件结算）、每人最多 3 张入梦中的卡牌，
1.0.1 起：入梦使用时算「打出」（会触发「你打出一张卡牌后」，受「不能打出」限制）；翻开时支援算「进场」、事件直接结算，不算再次打出；可以「如同在手牌中」打出的卡牌也可以入梦。

这些规则核心都做好了；卡只需要写自己特别的地方（加速、移动梦境、把支援翻面……），用 §5.3 的步骤。
入梦中的卡牌在核心里是一张代理支援，卡号 `c:dreaming:001`，匹配器写 `{"tag": "AssetIs", "contents": "c:dreaming:001"}`。

## 10. 剧本

剧本写在 manifest 的 `scenarios` 数组里，剧本里的遭遇卡、地点、场景、密谋就是 §1 的 JSON 卡。完整例子是睡谷传说的 `manifest.json`。

| 字段 | 说明 |
|---|---|
| `code` | 剧本编号，同卡号格式，如 `":slh:001"` |
| `name` / `nameZh` | 英文名 / 中文名 |
| `key` | 文字前缀，如 `"mod.slh"`；剧情文字放 `text.json` |
| `sideStory` / `sideStoryCost` | 支线剧本、要花的经验 |
| `cover` | 封面图 |
| `layout` | 地点在桌上的排法（字符串数组，`.` 是空位） |
| `intro` | 开场剧情 |
| `chaosBag` | 各难度的混沌袋：`{"easy": […], "standard": […], "hard": […], "expert": […]}` |
| `tokens` | 骷髅、异教徒、石板、远古邪物：`{"Cultist": {"value": [各难度的值，可以是表达式], "onResolve": [步骤]}}` |
| `setup` | 开局：`encounterDeck`（`{"code", "count"}` 列表）、`locations`、`acts`、`agendas`、`setAside`、`outOfPlay` |
| `resolutions` | 各结局，键是 `"1"`、`"2"`……：`{"steps": [ … ], "xp": true, "story": "$mod.slh.…"}`；`"none"` 是没走到结局就结束时 |
| `endings` | 1.0.0：结局图 `{"resolution1": "art/ending-1.webp"}`，结局故事页和结束页用它 |
| `reference` | 1.0.0：冒险参考卡 `{"front": 卡面, "art": …, "artBack": …}`（`front.type_code` 写 `"scenario"`），牌桌左上角剧本名悬停或点开看。只给界面，不算指纹 |

剧本里卡表没写 `encounter_code` 的卡，界面按「神话」阵营认作遭遇卡；自制剧本的弱点不会被抽成随机基础弱点。

## 11. 调查员（1.0.1 起）

调查员也是一张 JSON 卡：`"kind": "json"`、`"type": "investigator"`。能直接装的例子：[`examples/investigator-pack/`](../examples/investigator-pack/)。

| 放哪 | 写什么 |
|---|---|
| `def` | `classSymbols`、`cardTraits`、`"unique": true` |
| `meta` 的数值 | `health` `sanity` `willpower` `intellect` `combat` `agility`（不写各为 5 / 5 / 3 / 3 / 3 / 3） |
| `meta._abilities` | 能力，写法同 §4；`criteria` 用 `{"tag": "Self"}`，表示只有这名调查员自己能用 |
| `meta._elderSign` | 远古印记的数值：数字或表达式 |
| `meta._elderSignSuccessSteps` / `_elderSignFailureSteps` / `_elderSignSteps` / `_elderSignRevealSteps` | 远古印记的效果：检定成功后 / 失败后 / 结算时 / 揭示时 |
| `meta._onSetup` | 这名调查员的额外准备 |
| `meta._handlers`、`meta._modifiers` | 同 §3 |
| `front` | 界面：中英文名、`subname`、`text`、`back_text`、四项属性（`skill_willpower`…）、`health`、`sanity`、`"type_code": "investigator"`，以及 **`deck_options`、`deck_requirements`**（组牌工坊按它们列卡、验证） |
| `catalog` | 规则核心的组牌校验：**同样的** `deck_options`、`deck_requirements`，加 `"parallel": false`、`real_subname` |
| `portrait` | 和 `art` 同级：竖版头像小卡的图片，牌桌上用；不写就从卡图上裁。不算指纹 |

- `deck_options`、`deck_requirements` 用 ArkhamDB 的格式，两处要写得一模一样；不一样会出现工坊说能用、开局却被拦。
- 签名卡写在 `deck_requirements.card` 里；签名卡自己的 `front` 和 `catalog` 都写 `"restrictions": {"investigator": {"<调查员卡号>": "<调查员卡号>"}}`。
- 随机基础弱点写在 `deck_requirements.random`。
- 步骤里的「你」照样写 `$iid`；来源写 `{"tag": "InvestigatorSource", "contents": "$iid"}`。
- 已经试过的：组牌校验、开局、能力、远古印记、存读档、局域网联机、战役升级、交易卡牌。
- 游戏内 AI 不懂自制调查员的能力，需要的话用 `ai.json` 给提示（[ai-hints.md](ai-hints.md)）。

## 12. 出错时

- 写错的步骤（JSON 读不成引擎认得的消息、匹配器）**不会让游戏崩**，这一步什么都不做，界面上也不提示。
  所以每个分支（成功、失败、没有目标、上限……）都要在游戏里实际打到一次。
- `type` 不在 §1 的表里、`def` / `meta` 不是对象：安装和启动时就会被查出来，这个包被停用，Mod 页写明原因。
- 包里同一个卡号写了两次，也会在安装时被拒。
