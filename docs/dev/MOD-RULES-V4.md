# 优势与劣势、专注、随经验提高的可选等级、不计入张数和牌库时机

游戏 1.0.4 起可用。包使用 `api: 2`，在 manifest 顶层声明 `"requiresFeatures":["hooks-v1","hooks-v4"]`。显式声明后，支持功能检查的客户端会在核心缺少 hooks-v4 时提示升级。已有包无需改动，没写新字段的卡和官方规则完全一样。

这几组都是给自制内容用的规则，官方卡牌不会用到。

## 优势与劣势

给调查员加一个修正，不写 `contents` 就是标准的优势。下例是「你在调查时得到优势」，写在支援的 meta 里：

```json
{"_modifiers":[{"kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$controller"},
  "if":{"tag":"DuringSkillTest","contents":{"tag":"WhileInvestigating","contents":{"tag":"Anywhere"}}},
  "modifiers":[{"tag":"SkillTestAdvantage"}]}]}
```

步骤里用 `modify` 且不写 `window`，就只管本次检定：

```json
{"modify":{"target":{"tag":"InvestigatorTarget","contents":"$iid"},"modifiers":[{"tag":"SkillTestDisadvantage"}]}}
```

| 写法 | 作用 |
| --- | --- |
| `SkillTestAdvantage` | 揭示 2 个混乱标记，结算修正值较高的一个。其中同时有骷髅和自动失败时，结算自动失败。 |
| `SkillTestAdvantage`，`contents` 写 `{"reveal":3,"ignoreForcedAutoFail":true}` | `reveal` 填 2 或 3。`ignoreForcedAutoFail` 去掉上面那条骷髅与自动失败的例外。 |
| `SkillTestDisadvantage` | 揭示 2 个，结算较低的一个。其中有自动失败时，揭示的全部结算。 |
| `SkillTestHasAdvantage`、`SkillTestHasDisadvantage` | 检定匹配器，判断抵消后的结果，放进 `DuringSkillTest` 使用。 |

结算规则：

- 同向不叠加。有优势又有劣势时互相抵消，按普通检定揭示，两个匹配器都不成立。
- 比较的是标记当时的实际修正值，加倍、改值等效果先算。旧印和自动成功最高，自动失败最低，没有修正值按 0。
- 修正值相同时由玩家选，其余情况自动结算。
- 几个优势同时存在时，取 `reveal` 最大的那个。
- 调查员或本次检定带 `{"tag":"ScenarioModifierValue","contents":["advantageMayResolve","ElderSign"]}` 时，揭示的标记里有这种符号，玩家可以改为结算它。本来会强制结算的标记也列在选项里。
- 「再揭示一个」的效果在比较之后另外揭示，不参与比较。
- 优势和劣势在外层，其他改变揭示方式的效果在里层。参与比较的每一次揭示各开一次「将要揭示混乱标记」的时机，灵媒这类能力只改变当前这一次。用在第一次上，就是「揭示 3 个取消 2 个，再揭示第二个，两个取高」。次数限制照旧，能用几次就能改几次。
- 官方「揭示若干个，选择若干个」的效果同时存在时，每一次揭示都这样做一遍，选出来的结果再比较高低。

## 专注

支援，或会留在场上的事件，在 meta 里写一项：

```json
{"concentration":{"test":["health"]}}
```

`test` 填 `"health"`、`"sanity"`，或两个都填（每次检定由玩家选一种）。以下由核心处理，不用另写能力：

- 控制者受到伤害和/或恐惧后，对这张卡进行一次专注检定，失败则弃掉。由自己的支援承受的也算受到。
- 技能值是最大生命（或神智），难度是身上的伤害（或恐惧）。生命检定可投入战力和敏捷图标，神智检定可投入意志和智力图标，万能图标都可以。
- 专注检定中，标记的负修正值加倍。
- 同一个效果分几次造成的伤害和恐惧只检定一次，每次敌人攻击各算一次。检定在当前效果结算完之后进行。
- 每名调查员只能控制一张专注卡，新的进场就弃掉旧的。
- 任何快速玩家窗口都可以弃掉自己控制的专注卡。

| 写法 | 作用 |
| --- | --- |
| `{"tag":"ConcentrationLimit","contents":2}` | 加在调查员上，最多控制几张，多项取最大值。 |
| `ConcentrationNoDoubleNegative` | 加在调查员上，专注检定不再加倍负修正值。 |
| `SkipConcentrationTest` | 加在调查员上时不进行专注检定。加在造成伤害的那张卡上时，只有它造成的不检定。 |
| `ConcentrationTest` | 检定匹配器，本次是专注检定。 |
| `ConcentrationCard` | 卡牌匹配器，带 `concentration` 的卡，例如「在你打出一张专注卡后」。 |

## 可选等级随累计经验提高

`deck_options` 第一层条目写 `levelPerXp`，每有这么多经验，这一条的 `level.max` 提高 1，最高到 5：

```json
{"type":["event"],"level":{"min":0,"max":2},"limit":5,"levelPerXp":10}
```

- 1 至 50 的整数。同一条目必须写 `level.max`，不能和 `base_level` 混用，不能写在 `option_select` 里。
- front 和 catalog 两份 `deck_options` 要写一致。不用 build 覆写。
- 经验取两个数里较大的一个：本战役累计获得的经验（花掉的也算），或牌组里卡牌的总经验。独立模式和组牌工坊没有战役经验，就按牌组的总经验。总经验和工坊显示的「所需经验」是同一个数。
- 升级页列出的卡、价格和提交后的核心校验都按同一个上限。

`option_select` 一条最多列 256 个选项（旧核心是 64 个）。

## 不计入牌组张数

「某些卡不计入你的牌组张数」写在说这句话的那张卡的 front 和 catalog 上：

```json
{"deck_requirements":{"uncounted":{"trait":["Orb"],"code":[":mypack:012"]}}}
```

- `trait` 和 `code` 至少写一个，各 1 至 32 项。`code` 不带前面的 `c`。
- 牌组里有这张卡时，符合任一条的卡都不占张数，组牌页显示的张数和核心校验一致。几张卡说了同一件事只算一次。
- 说这句话的卡自己照常占张数，除非它也符合条件。弱点、永久卡和签名卡本来就不计数，不受影响。

## 牌库和混乱袋的时机

这些匹配器和其他时机一样写在能力的 `window` 里。

| 写法 | 时机 |
| --- | --- |
| `{"tag":"CardsEnterDeck","contents":["After",{"tag":"You"},{"tag":"AnyCards"}]}` | 一张或几张卡从别处进入某人的牌库之后，同一批只触发一次。`$w0` 是牌库的主人，`$w1` 是这批卡。 |
| `{"tag":"ShufflesDiscardIntoDeck","contents":["When",{"tag":"You"}]}` | 弃牌堆将要洗入牌库之前。 |
| `{"tag":"AddsChaosTokens","contents":["After",{"tag":"You"},"BlessToken"]}` | 有人往混乱袋加入祝福、诅咒、霜冻或血标记之后。连续加入的同一种标记只触发一次。加入者是正在结算的能力或打出的卡的控制者。 |

配套的修正，加在调查员上：

| 写法 | 作用 |
| --- | --- |
| `{"tag":"ShuffleDiscardOnlyAbove","contents":"$cardId"}` | 洗弃牌堆时只洗这张卡上面的部分。它离开弃牌堆后不再起作用。 |
| `{"tag":"SkillValueNotReducedBelow","contents":2}` | 混乱标记和遭遇卡的效果不能把检定的技能值降到这个数以下。自动失败仍然失败，自己的卡造成的减值不受保护。 |
| `{"tag":"CardSkillModifiersApplyToSkill","contents":["$cardId","SkillWillpower","SkillIntellect"]}` | 这张卡给你的「+N 前一项技能」改成加在后一项上，别的卡不受影响。用于「可以改为检定智力，该卡上的修正值也改为智力」。卡牌编号可以用 `{"get":"id","kind":"card","of":{"skillTest":"sourceCard"}}` 取得。 |

敌人重整也可以直接反应：`{"tag":"EnemyReadies","contents":["After",敌人匹配]}`，`$w0` 是 `EnemyTarget`，`EnemyWouldReady` 是重整之前。请显式声明 hooks-v4。旧核心只有登记过的官方卡在场时才会打开这个时机，hooks-v4 起作者卡在场同样会打开。

## 补充的读取和写法

| 写法 | 作用 |
| --- | --- |
| `_modifiers` 条目里的 `eachLet` | 和 `let` 一样的列表，但对 `each` 找到的每一项各算一次。例如 `each` 找到的是卡牌，用 `{"name":"cid","be":{"get":"id","kind":"card","of":"$c"}}` 取出编号，再写进按编号识别卡牌的修正。 |
| `{"get":"EventOwner","kind":"event","of":"$id"}` | 事件的所有者。`EventController` 是控制者，`EventCard` 是卡牌本身。 |
| `{"get":"liveIcons","kind":"card","of":"$c"}` | 卡牌现在的技能图标列表，包括本次检定中得到的。卡面印的图标仍用 `skills`。 |
| `{"get":"tokenValue","kind":"chaosToken","of":"$t"}` | 已揭示标记现在的修正值，场景符号和各种改动都算进去。自动失败和自动成功读出 `null`。只在检定中有值。 |
| `{"get":"fight","kind":"card","of":"$c"}`，还有 `evade`、`health` | 敌人卡面印的数值，敌人不在场也能读。没有这个数时是 `null`。 |
| `{"get":"token:Horror","kind":"enemy","of":"$e"}` | 上面有几个这种标记，没有就是 0。`kind` 可写 enemy、event、investigator、location、treachery。支援从 hooks-v1 起就能读。 |
| `{"skillTest":"sourceCard"}` | 发起本次检定的卡牌，例如正在使用的法术支援。没有对应的卡时是 `null`。 |
| `{"get":"TreacheryCardsUnderneath","kind":"treachery","of":"$id"}` | 诡计底下的卡牌列表。`TreacheryOwner` 是所有者，`TreacheryCard` 是卡牌本身。用 `PlaceUnderneath` 消息、目标写 `TreacheryTarget` 来放置；诡计离场时，底下的卡进入各自主人的弃牌堆。 |
| `{"completedScenarios":true}` | 本战役已完成的冒险列表，独立模式是空的。 |
| `{"encounterDeck":true}` | 遭遇牌堆，第一项是顶上那张。改好顺序后可以用 `SetEncounterDeck` 消息放回去。 |
| `_modifiers` 里的 `$controller` | 卡在威胁区或游戏区时也有值。技能卡读出的是它的拥有者。 |
| 事件的 `InYourDiscard`，或能力写 `"zone":"discard"` | 事件在你弃牌堆中时可用的能力。卡牌定义要有 `"outOfPlayEffects":["InDiscardEffect"]`。支援和技能一直可以这样写，事件从 hooks-v4 起可以。 |

## 放使用标记，和改变牌组张数

给场上支援放充能、秘密等使用标记时，只选自己写了这种标记的支援：`{"tag":"AssetWithUseType","contents":"Charge"}`。核心的官方卡从 1.0.4 起也这样判断，没有使用标记的支援不能放。

作者卡可以改变牌组张数，1.0.1 起就能用：卡的 `front` 和 `catalog` 都写 `"deck_requirements":{"size":5}`，负数为减少。

## 排错

安装失败时先看错误提示中的字段路径，确认客户端和核心都支持 hooks-v4。先运行以下命令，然后按[示例说明](../../examples/hooks-v4/)在游戏中验证效果。更多检查见[社区贡献规范](COMMUNITY-CONTRIBUTING.md)。

```sh
python -B tools/check-dev.py examples/hooks-v4/manifest.json --core-json devkit/runtime/core.json
```
