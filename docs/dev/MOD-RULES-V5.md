# 免于被击败、改生成地点、放逐改移除、幕间和单独牌组

游戏 1.0.4 起可用。包使用 `api: 2`，在 manifest 顶层声明 `"requiresFeatures":["hooks-v1","hooks-v5"]`。显式声明后，支持功能检查的客户端会在核心缺少 hooks-v5 时提示升级。没写新字段的包和官方规则完全一样。

## 按文字筛卡时算上定制后的文字

`buildql_query` 的 `text` 字段平时只看卡面印刷的文字。包声明 `hooks-v5` 后，可定制的卡也会看升级表：

```json
{"buildql_query":"text == '移除'","level":{"min":0,"max":5}}
```

- 某一格的文字符合条件时，这一格填满后牌组才能带这张卡，没填满时照样不能带。例如「敏锐直觉」只有最后一格写了「移除」，填满五个框之后才算。
- 这一格由定制改写的文字和升级表上的说明都算。中文卡表的行数和格数对不上时，只看英文和升级表说明。
- 等级照常按已填的经验计算，所以 `level` 的上下限要自己写够。
- 组牌工坊、升级页和核心校验用同一个结果。工坊列表会把可能符合的卡列出来，没填满就加入时会提示不符合牌组条件。
- `!=`、`!==` 这类否定条件只看没有定制时的文字。
- 只声明 `hooks-v1` 的旧包结果不变。

禁卡表改写过文字的卡，按牌组选用的那一版禁卡表算。例如 `text ?? ['移除','移出游戏','放逐']`，牌组不用禁卡表时能带 525 种，选第 6 版起「美满结局」「三条A」等 5 种卡也能带，选第 9 版起不能再带「透特之血」。以后禁卡表更新，卡池会跟着变，不用改 Mod。禁卡表的中文多写「移出游戏」，查询里要一起写上。

## 不能加入基础弱点的调查员

调查员的 `meta` 写 `"noBasicWeakness": true`，游戏中和战役中都不会再把基础弱点加入该调查员的牌组。写了「加入牌组」的剧情卡和其他弱点不受影响。`deck_requirements.random` 要写成空列表，开局才不会抽基础弱点。

## 免于被击败

在「将被击败」的时机里写 `cancelInvestigatorDefeat`，这次就不会被击败。下面是「承受 1 点肉体创伤，然后保留你的 1 点生命和神智，直到本轮结束前你的生命和神智不会低于 1 点」：

```json
{"_abilities":[{
  "type":{"tag":"ReactionAbility","window":{"tag":"InvestigatorWouldBeDefeated","contents":["When",{"tag":"ByAny"},{"tag":"You"}]},"cost":{"tag":"Free"}},
  "criteria":{"tag":"Criteria","contents":[{"tag":"ControlsThis"}]},
  "steps":[
    {"cancelInvestigatorDefeat":"$iid"},
    {"push":{"tag":"SufferTrauma","contents":["$iid",1,0]}},
    {"windowModifier":{"window":{"tag":"EffectRoundWindow"},"target":{"tag":"InvestigatorTarget","contents":"$iid"},
      "modifiers":[{"tag":"HealthNotReducedBelow","contents":1},{"tag":"SanityNotReducedBelow","contents":1}]}}
  ]
}]}
```

- 这个时机在伤害和恐惧放到调查员身上之前。`HealthNotReducedBelow` 和 `SanityNotReducedBelow` 会让超出的部分放不上去，所以正好剩 1 点。
- 只写 `cancelInvestigatorDefeat` 时，伤害照常放上去，下次再检查时仍会被击败。要同时治疗，或加上面两种修正。
- `CannotBeDefeated` 加在调查员上时，也会挡住因伤害和恐惧被击败。直接阵亡或发疯不受这些修正影响。
- 敌人用 `{"cancelEnemyDefeat":"$e"}`。

## 改变敌人的生成地点

在 `EnemyWouldSpawnAt` 的时机里写 `changeSpawnLocation`，`$w0` 是将要生成的敌人。下面是「当一个非精英敌人将要生成时，弃掉此卡：改为在你所在的地点生成」：

```json
{"_abilities":[{
  "type":{"tag":"ReactionAbility","window":{"tag":"EnemyWouldSpawnAt","contents":[{"tag":"NotEnemy","contents":{"tag":"EnemyWithTrait","contents":"Elite"}},{"tag":"Anywhere"}]},"cost":{"tag":"DiscardCost","contents":[{"tag":"FromPlay"},{"tag":"AssetTarget","contents":"$id"}]}},
  "criteria":{"tag":"Criteria","contents":[{"tag":"ControlsThis"}]},
  "steps":[
    {"changeSpawnLocation":{"enemy":"$w0","location":{"first":{"query":{"kind":"location","matcher":{"tag":"LocationWithInvestigator","contents":{"tag":"InvestigatorWithId","contents":"$iid"}}}}}}}
  ]
}]}
```

`NonEliteEnemy` 是核心内部的简写，JSON 里要写成上面的 `NotEnemy`。

## 放逐改为移除，卡牌被移除后

「当你的卡牌将要被放逐时，改为将其移除游戏。每当你的卡牌被移除后，每移除 1 张就获得 1 点资源」：

```json
{"_modifiers":[{"kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$controller"},"modifiers":[{"tag":"RemoveFromGameInsteadOfExile"}]}],
 "_abilities":[{
  "type":{"tag":"ForcedAbility","window":{"tag":"CardIsRemovedFromGame","contents":["After",{"tag":"You"},{"tag":"AnyCard"}]}},
  "criteria":{"tag":"Criteria","contents":[{"tag":"ControlsThis"}]},
  "steps":[{"push":{"tag":"TakeResources","contents":["$iid",1,"$source",false]}}]
}]}
```

- `RemoveFromGameInsteadOfExile` 加在调查员上时，对该调查员拥有的所有卡生效，也可以只加在一张卡上。改为移除的卡战役结束后仍在牌组里，不用重新购买。
- `CardIsRemovedFromGame` 每张卡触发一次，`$w0` 是卡牌的拥有者，`$w1` 是这张卡。开局准备、没有拥有者的卡，以及调查员出局时一并移除的卡不触发。
- 真正的放逐不算移除，不触发这个时机。

`cancelEnemyDefeat` 以前写在支援、事件上不起作用，hooks-v5 起任何卡都可以用。依赖这项行为时请显式声明 hooks-v5。

## 幕间花费经验

调查员卡的 `meta` 写 `_interlude`，每两局之间会执行一次。也可以写在牌组或剧情卡里的任何卡上。下面是「每个幕间你都可以花费经验来治疗创伤，每花费 5 点经验就治疗 1 点任意创伤」：

```json
{"_interlude":[{"when":{"gte":[{"get":"availableXp","kind":"investigator","of":"$iid"},5]},"then":[
  {"choose":{"done":"不再治疗","options":[
    {"label":"花费5点经验，治疗1点肉体创伤","criteria":{"gt":[{"get":"InvestigatorPhysicalTrauma","kind":"investigator","of":"$iid"},0]},
     "steps":[{"spendXp":{"amount":5}},{"push":{"tag":"HealTrauma","contents":["$iid",1,0]}},{"again":true}]},
    {"label":"花费5点经验，治疗1点精神创伤","criteria":{"gt":[{"get":"InvestigatorMentalTrauma","kind":"investigator","of":"$iid"},0]},
     "steps":[{"spendXp":{"amount":5}},{"push":{"tag":"HealTrauma","contents":["$iid",0,1]}},{"again":true}]}
  ]}}]}]}
```

- 打完至少一局后，在继续战役的画面前执行，同一次幕间只有一次。同一种卡有多张也只执行一次。没参加过上一局之前任何一局、已阵亡或发疯的调查员不执行。
- `availableXp` 是还能随意花的经验，不包括已花的和限定用途的。
- `spendXp` 花掉经验。不会检查够不够，先用条件判断。
- `later` 把一组步骤排到前面的事都结算完之后再执行。`again` 把所在的这一组从头再执行一遍，只能写在 `_interlude` 或 `later` 里，要保证会停下来。

## 单独的牌组

`buildDeck` 从调查员的牌组里选出指定张数，洗成一个单独的牌组。牌组名自己起，也可以写 `$mod.包名.键` 引用包里的文字。写在调查员的 `_onSetup` 里就在抽起始手牌之前执行：

```json
{"_onSetup":[{"buildDeck":{"name":"遗物牌组","amount":12,"label":"选择12张遗物卡",
   "matcher":{"tag":"CardMatches","contents":[{"tag":"CardWithTrait","contents":"Relic"},{"tag":"NotCard","contents":{"tag":"PermanentCard"}}]}}}],
 "_abilities":[{"type":{"tag":"FastAbility'","cost":{"tag":"Free"},"actions":[]},"criteria":{"tag":"Criteria","contents":[{"tag":"Self"}]},
  "limit":{"tag":"PlayerLimit","contents":[{"tag":"PerRound"},1]},"steps":[
   {"let":"top","be":{"take":{"namedDeck":"遗物牌组"},"times":3}},
   {"chooseFrom":{"over":"$top","kind":"card","bind":"c","show":true,"optional":true,"declineLabel":"都不选","steps":[
     {"choose":{"options":[
       {"label":"放置入场","steps":[{"let":"cid","be":{"get":"id","kind":"card","of":"$c"}},{"push":{"tag":"ObtainCard","contents":"$cid"}},{"push":{"tag":"PutCardIntoPlay","contents":["$iid","$c",null,{"tag":"NoPayment"},[]]}}]},
       {"label":"移除它，发现你所在地点的1个线索","steps":[{"push":{"tag":"RemovePlayerCardFromGame","contents":[true,"$c"]}},{"discover":{"amount":1}}]}
     ]}}]}},
   {"later":[{"namedDeck":{"name":"遗物牌组","do":"shuffle"}}]}
 ]}]}
```

- 符合条件的牌不多于 `amount` 时全部拿走，不再询问。
- 表达式 `{"namedDeck":"遗物牌组"}` 是牌组里的牌，最上面的在最前。在比较里直接当张数用。`"of"` 可以指定别的调查员。
- `{"draw":{"from":"遗物牌组","amount":1}}` 从这个牌组抽牌。
- `{"namedDeck":{"name":…,"do":…,"cards":…}}` 里 `do` 可以写 `shuffle`、`top`、`bottom`、`shuffleInto`，后三个把 `cards` 从任何地方移到这个牌组。
- `chooseFrom` 新增 `"show": true`，选择时把这些牌摆出来；`"amount": n` 一次选出 n 张不同的牌。
- 单独的牌组只在这一局里存在，战役牌组不变。牌桌上放在牌库左边，牌面朝下。
- 组牌时要求带够张数，写官方就有的条目：`{"trait":["relic"],"permanent":false,"virtual":true,"atleast":{"traits":1,"min":12},"error":"…"}`。

## 影响下一局的效果和限定用途的经验

`remember` 记下一个值，战役里之后每一局都能用 `{"remembered":"键"}` 读到，没记过时是空值。下面是遗物牌组剩余张数的三档效果：

```json
{"_abilities":[{
  "type":{"tag":"ForcedAbility","window":{"tag":"GameEnds","contents":"When"}},
  "criteria":{"tag":"Criteria","contents":[{"tag":"ControlsThis"}]},
  "steps":[{"let":"left","be":{"namedDeck":"遗物牌组"}},{"case":[
    {"if":{"gte":["$left",10]},"steps":[{"push":{"tag":"SufferTrauma","contents":["$iid",0,1]}}]},
    {"if":{"gte":["$left",7]},"steps":[{"remember":{"key":"mypack.horror","value":1}}]},
    {"if":{"lte":["$left",3]},"steps":[{"gainXp":{"amount":2,"trait":"Relic"}}]}
  ]}]}],
 "_handlers":[{"on":"Begin","global":true,"requires":[["$0","InvestigationPhase"],[{"remembered":"mypack.horror"},1]],"steps":[
   {"remember":{"key":"mypack.horror","value":null}},
   {"push":{"tag":"InvestigatorMessage","contents":{"tag":"InvestigatorAssignDamage_","contents":["$controller","$source",{"tag":"DamageAny"},0,1]}}}
 ]}]}
```

- 键前面加上包名，免得和别的 Mod 撞车。按调查员分开记。值可以是数字、文字、列表。独立模式打完就没有了。
- `gainXp` 不写 `trait` 就是普通的额外经验。写了 `trait` 时，这些经验只能用来购买或升级有这个属性的卡，升级画面会单独列出。记录里显示这张卡的名字，也可以写 `label`。

## 这一局把卡交给别人

`giveCards` 把卡交给另一位调查员，直到这一局结束。下面是「每场游戏开始前，你可以与另一位调查员交换专属卡牌（不包括弱点）」：

```json
{"_onSetup":[{"later":[{"chooseFrom":{"query":{"kind":"investigator","matcher":{"tag":"NotInvestigator","contents":{"tag":"InvestigatorWithId","contents":"$iid"}}},
  "bind":"other","optional":true,"declineLabel":"不交换","steps":[
    {"let":"mine","be":{"query":{"kind":"card","matcher":{"tag":"ExtendedCardMatches","contents":[{"tag":"InDeckOf","contents":{"tag":"InvestigatorWithId","contents":"$iid"}},{"tag":"BasicCardMatch","contents":{"tag":"CardMatches","contents":[{"tag":"SignatureCard"},{"tag":"NonWeakness"}]}}]}}}},
    {"let":"theirs","be":{"query":{"kind":"card","matcher":{"tag":"ExtendedCardMatches","contents":[{"tag":"InDeckOf","contents":{"tag":"InvestigatorWithId","contents":"$other"}},{"tag":"BasicCardMatch","contents":{"tag":"CardMatches","contents":[{"tag":"SignatureCard"},{"tag":"NonWeakness"}]}}]}}}},
    {"giveCards":{"cards":"$mine","to":"$other"}},
    {"giveCards":{"cards":"$theirs","to":"$iid"}}
  ]}}]}]}
```

- 默认洗进对方的牌库，写 `"into":"hand"` 改为加入手牌。这一局里对方就是它们的拥有者。
- 战役牌组不变，下一局各自带回自己的卡，也不会占用组牌张数。
- `SignatureCard` 能认出官方调查员的专属卡。Mod 的专属卡（包括专属弱点）要在自己的 `def` 里标明归谁，例如 `"deckRestrictions":[{"tag":"Signature","contents":"c:mypack:001"}]`，不写就找不到。
- 要限定属性时，在 `matcher` 里再加 `InvestigatorWithTrait`。

## 平行调查员的正背面

自制调查员也可以有平行版。平行版另写一张调查员卡，front 和 catalog 都加上：

```text
"parallel": true, "alt_art_investigator": true, "alternate_of_code": ":mypack:001"
```

`alternate_of_code` 是原版的卡号。新建牌组时可以分别选正面和背面。

这一项不需要 hooks-v5，更新客户端即可。

## 排错

安装失败时先看错误提示中的字段路径，确认客户端和核心都支持 hooks-v5。先运行以下命令，然后按[示例说明](../../examples/hooks-v5/)在游戏中验证效果。更多检查见[社区贡献规范](COMMUNITY-CONTRIBUTING.md)。

```sh
python -B tools/check-dev.py examples/hooks-v5/manifest.json --core-json devkit/runtime/core.json
```
