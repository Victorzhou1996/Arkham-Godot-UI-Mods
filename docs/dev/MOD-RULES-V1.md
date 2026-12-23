# 开发版调查员组牌与规则钩子 v1

支持 `hooks-v2` 的开发核心扩展了跨区域特性、关键词与换槽判定，新增按项豁免支援能力费用。需要这些行为时请看 [v2 写法和适用范围](MOD-RULES-V2.md)。下表保留 v1 兼容范围。

用 [测试调查员](../../examples/hooks-v3/manifest.json) 起步。下面片段都合并进已有对象，保留原来的卡号、属性、专属卡和牌库要求。包根设置 `"api":2`、`"dev":true`。在开发版的 `core.json` 里查看 `modFeatures`，不要自行改这个文件。

| 用途 | 能力名 | 写在哪里 |
| --- | --- | --- |
| 组牌时按印刷字段筛卡 | `buildql-v1` | JSON 调查员的 `front.deck_options[]` 或 `catalog.deck_options[]` |
| 游戏中按目标产生修正 | `hooks-v1` | JSON 卡的 `meta._hooks[]` |
| 游戏中计算动态数值 | `hooks-v1` 加同包 AHJ1 | 钩子条目的 `wasmCall`，见[混合卡](MOD-JSON-WASM.md) |

可在包根声明 `"requiresFeatures":["buildql-v1","hooks-v1"]`，只写实际依赖。新版安装预览和加载器也会从上述写法自动判断。未知或缺失的能力会让整包停用并提示所需名称。直接写底层修正的包请显式声明依赖。旧客户端可能忽略新字段，联机使用相同客户端、核心、卡表和包。正式版 1.0.2 与开发版 dev-20261221.2 均不具备这两项能力。

## 按卡背条件组牌

例如允许等级 0 的探求者牌，另可带至多两张等级 0、带战斗图标的支援。把下面的数组作为 `deck_options`。原有其他组牌途径要保留时，将新行追加到原数组。

```json
[
  {"buildql_query":"faction == 'seeker' & level = 0"},
  {"buildql_query":"type == 'asset' & combat > 0","level":{"min":0,"max":0},"limit":2}
]
```

同一行内，查询与原有等级、职阶等条件取交集。多行沿用组牌器的准入与限额分配规则。零命中时这一行不能放行任何牌。专属限制、卡组大小、经验和张数上限仍生效。取消单卡张数上限见[翻面与张数](MOD-FLIP-COPIES.md)。

只填一侧会自动补齐另一侧。两侧都填须完全一致。只接受第一层条目，不能放在 `option_select`、副牌库或 `build` 覆盖中。加载器用随版工坊卡表和本包同时具备 front、catalog 的卡计算结果，其他包、当前语言、玩家收藏与对局状态均不参与。命中任一印刷记录就收录其原卡号，按字符串排序去重。工坊和规则核心读取相同的 `buildql_codes`，作者不能手填。展开结果计入规则指纹，换卡表后要复测。

### 查询速查

这是静态 BuildQL 子集。下表列完 v1 字段。

| 类型 | 字段 | 示例 |
| --- | --- | --- |
| 字符串 | `id name type subtype faction pack trait slot text` | `trait == 'Item' & text = 'Gain resources'` |
| 整数 | `level cost health sanity deck_limit` | `cost <= 2 & level = 0` |
| 技能图标数 | `willpower intellect combat agility wild` | `willpower >= 2` |
| 布尔 | `unique permanent myriad exceptional multiclass heals_horror heals_damage` | `heals_horror = true` |

- `&` 先于 `|`，可用括号分组。比较字符串忽略大小写，单、双引号均可。卡号带前导零，要加引号。
- `=` 是宽松包含，多个词在同一行依次出现，间隔至多 20 字符。`==` 为完整值相等，唯独 `text` 表示连续片段。否定用 `!=`、`!==`。
- `?` 和 `??` 分别表示列表中任一项宽松或精确命中，如 `id ?? ['01088','01089']`。否定用 `!?`、`!??`。整数另可用 `< <= > >=`。缺图标按 0，其他缺失的数值或字符串可用 `= null`。
- 名称、特性、槽位及正背面文字读取卡表提供的本地和原文字段。1.0.4 里若要匹配定制后的文字，请声明 hooks-v5 并参阅[文字筛卡](MOD-RULES-V5.md)。职阶读取最多三个职阶代码。治疗字段可简写为 `hh`、`hd`，优先用卡表 tags，缺失时用英文治疗句式推断。中文自制牌建议提供准确原文或标签。
- 每包最多 64 行查询、32 种不同查询。每条 2048 字符、32 个比较、16 层括号，每列表 32 项、字符串 256 字符。不能使用正则、字段互比、脚本或当前卡组查询。

## 五个钩子

以下数组可放入调查员的 `meta._hooks`。第一项让该调查员少承受 1 点伤害并免疫恐惧。第二项让打出支援少花 1 资源。后三项分别增加特性、移除指定卡的关键词、让指定卡可用法术槽代替手部槽。实际使用时换成自己的卡号和条件。

```json
[
  {"hook":"onAssignDamage","kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$id"},"damage":-1,"preventHorror":true},
  {"hook":"onCalculateCost","kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$id"},"card":{"tag":"CardWithType","contents":"AssetType"},"amount":-1},
  {"hook":"onResolveTraits","kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$id"},"add":["Item"]},
  {"hook":"onResolveKeywords","kind":"card","matcher":{"tag":"BasicCardMatch","contents":{"tag":"CardWithCardCode","contents":"01159"}},"remove":["Surge"]},
  {"hook":"onCheckSlot","kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$id"},"from":"HandSlot","to":"ArcaneSlot","card":{"tag":"CardWithCardCode","contents":"01030"}}
]
```

| hook | 参数 | 合并与适用范围 |
| --- | --- | --- |
| `onAssignDamage` | `damage`、`horror` 为有符号增量，`preventDamage`、`preventHorror` 为布尔值 | 调查员每次实际承受时相加，最低 0。对应免疫优先，普通和直接均适用。创伤、发疯和阵亡用[独立开关](MOD-INVESTIGATOR-EXTENSIONS.md)。 |
| `onCalculateCost` | `card` 为 CardMatcher，`amount` 正数增加、负数减少 | 调查员打出匹配牌的资源费用，增减合并，最低 0。延迟费用 DeferredCost 除外。 |
| `onResolveTraits` | `add`、`remove` 为特性字符串数组 | 核心查询目标当前特性时使用。同名移除优先。自定义特性使用包专属名字。 |
| `onResolveKeywords` | `add`、`remove` 仅接受 `Peril`、`Surge`，卡目标还可用布尔值 `noSurge`、`ignoreRevelation` | 抽取时用 `kind=card` 匹配实际卡。移除优先，NoSurge 阻止 Surge。目标要在判定时仍能匹配。 |
| `onCheckSlot` | `from` 是需要的槽，`to` 是可替代的槽，`card` 可选 | 调查员优先用原槽。缺省作用于全部牌，指定 card 时按印刷卡匹配。单向、去重、无传递，一个槽不能占两次。 |

每卡 1 至 64 项，每个增减量为 -1000 到 1000 的整数，每个增删列表 1 至 32 个不重复名称，单个名称最多 80 字符。槽名为 `HandSlot BodySlot AllySlot AccessorySlot ArcaneSlot TarotSlot HeadSlot`。

`kind` 是被修正的目标。特性和关键词可指定 `card investigator asset enemy location treachery event skill`，其他三项用 `investigator`。调查员自身用 `$id`，受控支援的控制者用 `$controller`。卡目标的 matcher 是 ExtendedCardMatcher，基本条件套 `BasicCardMatch`。费用或换槽的 card 直接填 CardMatcher。修正只在核心查询对应目标时生效，不会改写印刷卡表，也不会把所有查印刷值的规则改成查动态值。

### 动态计算

加载器把钩子按顺序追加到已有 `meta._modifiers`。可以沿用 `requires`、`let`、`if`、`each`、`eachBind`。每一项至少提供一个有效修正或 `wasmCall`。例如同包编译 [hooks.c](../../sdk/hybrid/hooks.c)，设置包根 `"wasm":"hooks.wasm"` 后，在还没有执行行动时获得 2 资源折扣。

```json
{"hook":"onCalculateCost","kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$id"},"wasmCall":{"slot":10,"args":{"taken":"$actionsTaken"}}}
```

Wasm 每个绑定环境计算一次，走 AHJ1 模式 2，只能返回 `modifierJson`。静态先加入，动态失败保留静态。不要依赖调用次数、加载顺序或模块可变状态。钩子无法插入新的结算时点，要求玩家作选择或改变流程时需另用已有能力、消息或提议核心扩展。

### 排错

- 提示需要能力时核对开发核心和客户端。遇到 `deck_options[i].buildql_query` 按字符位置检查字段、引号和括号。数组从 0 开始。
- `meta._hooks[i]` 提示定位到作者条目。展开后的 `_modifiers` 下标还包含原有修正。动态错误看包、卡、slot、mode 和返回数组下标。
- 加载检查字段、目标种类和基本结构。复杂 matcher、占位符和具体结算时机仍要用命中与不命中的局面验证。只看到修正登记成功不能证明规则消费了它。

[社区贡献与测试](COMMUNITY-CONTRIBUTING.md) · [构造器速查](MOD-CONSTRUCTORS.md)
