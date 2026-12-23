# 给 AI 助手：怎样帮用户写一个诡镇奇谈 mod

你在帮用户给「诡镇奇谈」（非官方的《诡镇奇谈卡牌版》客户端）写 mod（卡牌或剧本）。照下面做，不要凭印象补接口。先确认目标游戏版本，再查[作者指南](docs/dev/README.md)和[版本记录](CHANGELOG.md)。1.0.3 支持同卡 JSON + Wasm、BuildQL 和 hooks-v1 至 v3。1.0.4 还支持 [hooks-v4](docs/dev/MOD-RULES-V4.md) 和 [hooks-v5](docs/dev/MOD-RULES-V5.md)。利用这些扩展时写 api 2，并在 requiresFeatures 中声明实际依赖，勿把 hooks 版本号写进 api。

## 先选写法

| 用户要的 | 用 |
|---|---|
| 玩家卡（支援、事件、技能），效果不止加值、加槽位 | **JSON 卡语言**（接口 2）：[docs/json-cards.md](docs/json-cards.md) |
| 遭遇卡、地点、敌人、整个剧本 | JSON 卡语言 |
| JSON 说不出来的支援卡效果 | C → wasm（接口 2）：[docs/wasm.md](docs/wasm.md) |
| 只加值、加槽位、发起攻击的简单支援卡 | JavaScript（接口 1）：下面 §0–§5 |
| 调查员卡 | JSON 卡语言，要游戏 1.0.1：[docs/json-cards.md](docs/json-cards.md) §11，从 [`examples/investigator-pack/`](examples/investigator-pack/) 复制起步 |

用 JSON 时，照 [§6](#6-json-卡接口-2) 做；§0–§5 是 JavaScript 卡的规矩。

## 0. 先读（JavaScript 卡）

1. [docs/manifest.md](docs/manifest.md)：manifest 每个字段（类型、取值、限制）。
2. [docs/script-api.md](docs/script-api.md)：事件、事实、指令、`lib`、确定性规矩。
3. [docs/fx.md](docs/fx.md)、[docs/ai-hints.md](docs/ai-hints.md)：动效、AI 提示（可选）。
4. [examples/minimal-pack/](examples/minimal-pack/)：能装上的完整例子，从它复制起步。
5. [schemas/manifest.schema.json](schemas/manifest.schema.json)：写完拿它校验。

## 1. 硬规矩

**接口只有文档里写的这些。**
- 事件只有 1～5（`EV.ENTER_PLAY` `EV.ABILITIES` `EV.MODIFIERS` `EV.USE_ABILITY` `EV.PASSED`）。
- 事实只有 `FACT.ABILITY` `FACT.ARCANE_FILLED` `FACT.DECK_SIZE`，而且只在文档表里写的事件给。
- 指令只有 1～6（`ADD_SLOT` `FIGHT_ABILITY` `SKILL_MOD` `DAMAGE_MOD` `BEGIN_FIGHT` `MAY_PLACE_TOP_AS_PROXY`），每条只在它那一行的事件里有效。
- **用户要的效果这些指令做不到时（抽牌、获得资源、治疗、反应能力、快速能力、事件卡、技能卡、盟友的生命 / 理智、「每轮限一次」、读别的卡的状态……），不要在 JavaScript 里硬凑：改用 JSON 卡（§6），JSON 也做不到再告诉用户「这一版的接口做不到」，列出差什么。不要编新的 op 编号、事件号、事实下标，不要拿现有指令凑一个近似效果而不说明。**
- JavaScript 卡只做支援卡（`asset`）和代理卡（`proxy`），`"api": 1`。要做别的卡型、剧本，改用 JSON 卡（§6）。

**脚本必须是确定性的纯函数。**
- 结果只取决于 `event` 和 `facts`；只用整数；返回的每个数都是整数。
- 不用 `Math.random`、`Date`、任何 I/O；不靠全局变量在两次调用之间记东西。
- 不认识的事件返回 `[]`；返回数组里不能混 `false` / `null`（用 `lib.card` 时它会过滤）。
- 不要自己定义 `EV` `FACT` `OP` `SLOT` `SKILL` `lib`，它们由游戏提供（`lib` 要 manifest 写 `"lib": true`）。

**manifest 的类型和拼写。**
- `version` 是字符串；`api` 是整数 `1`；`cost` / `level` 是整数。
- 卡的 `name` 是**英文字符串**（不能是 `{zh,en}`）；中文名写在 `front.name`。
- `classes` / `skills` / `slots` / `kind` 只能用文档列出的小写英文词。拼错会让规则核心拒绝登记，用户**所有** mod 卡都失效。
- `traits` 用英文官方特性名（`Item`、`Weapon`、`Melee`、`Spell`……），`catalog.traits` 写成 `"Item. Weapon. Melee."`。
- 卡号 `:前缀:三位编号`；`front.code`、`catalog.code` 和卡号完全一样；前缀、`front.pack_code`、`catalog.pack_code` 保持一致。
- 能放进牌组的卡写 `catalog`，并在 `catalog` 里写 `"encounter_code": null`（不写的话 1.0.0 开局时这张卡不算牌组张数）；代理卡不写 `catalog`，`front` 里写 `encounter_code`。

**内容。**
- 不复制官方卡的卡图、卡文，不冒充官方卡。卡名、卡文由用户定；你起草时标明是草稿。
- 中文卡文用语照游戏已有卡的写法（「[action]：<b>攻击</b>。本次攻击得到+1[combat]。」「法术槽位」「手部」）；拿不准的术语问用户，不要自己造。
- `pack_name` 带「（自制）」。
- 包里不要放密钥、个人信息、可执行文件。

## 2. 交付物

一个文件夹，至少：

```
<包名>/
  manifest.json
  <卡>.js          每张有规则的卡一个
  ai.json          可选
```

再给用户：每张卡「卡文 → 事件 → 指令」的对照说明，和一组 `tools/selftest.mjs` 命令及预期输出。

## 3. 写之前先对一遍

把卡文拆成句子，每句找到对应的事件和指令：

| 卡文 | 怎么实现 |
|---|---|
| 你拥有 N 个额外的 X 槽位 | `ENTER_PLAY` → `[OP.ADD_SLOT, SLOT.X, N]` |
| [action]：攻击 | `ABILITIES` → `[OP.FIGHT_ABILITY, n, 0]`；`USE_ABILITY`（`ABILITY == n`）→ `[OP.BEGIN_FIGHT, n, 0]` |
| 本次攻击得到 +N [技能] | `MODIFIERS`（`ABILITY == n`）→ `[OP.SKILL_MOD, SKILL.X, N]` |
| 本次攻击 +N 伤害 | `MODIFIERS`（`ABILITY == n`）→ `[OP.DAMAGE_MOD, N, 0]` |
| 按法术槽位被占用数变化 | `MODIFIERS` 里读 `facts[FACT.ARCANE_FILLED]` |
| 检定成功时，你可以把牌库顶 1 张面朝下放成 ×× | `PASSED`（`ABILITY == n`，`DECK_SIZE > 0`）→ `[OP.MAY_PLACE_TOP_AS_PROXY, 代理卡编号, 0]`，再写一张 `"kind": "proxy"` 的代理卡 |

有任何一句对不上，停下来告诉用户。

## 4. 检查清单

- [ ] manifest 用 schema 校验通过；`id` 合规；`version` 是字符串。
- [ ] 每张能进牌组的卡的 `catalog` 里有 `"encounter_code": null`。
- [ ] 每张卡：`code` / `front.code` / `catalog.code` 一致；`name` 是英文字符串；`classes` `skills` `slots` `traits` 拼写对。
- [ ] `front` 有中英文名、中英文卡文、`type_code`、`faction_code`、`pack_code`、`xp`、`cost`、`deck_limit`、技能图标数；能力每个单独一行，以 `[action]` 开头。
- [ ] `script` 指的文件存在；`"lib": true` 时才用 `lib.*`。
- [ ] 每个事件都用 `node tools/selftest.mjs` 问过（含不认识的事件号，应得 `[]`），结果和卡文一致。
- [ ] 没有用到文档以外的编号；没有随机、时间、浮点、全局状态。
- [ ] `fx`（如果写了）：时机、效果、颜色、音效名都在列表里；`text` 不超过 12 个字；音效文件在包里、≤ 1 MB。
- [ ] 提醒用户：装进游戏实际打一遍（[docs/testing.md](docs/testing.md)）；发布后不要改卡号；包里文件一改旧存档就对不上。

## 5. 常见错误

| 错误 | 后果 |
|---|---|
| `"version": 1`（数字） | 包装不上 |
| 卡的 `"name": {"zh": …, "en": …}` | 规则核心拒绝登记，所有 mod 卡失效 |
| `"classes": ["Mystic"]`、`"slots": ["hands"]` | 同上 |
| 只回答 `FIGHT_ABILITY`，`USE_ABILITY` 不回答 `BEGIN_FIGHT` | 能力用了，不发起攻击 |
| `MODIFIERS` 里不看 `FACT.ABILITY` | 卡上有两个能力时加值给错 |
| 不认识的事件抛错，或也返回了指令 | 以后加新事件时老卡出错或做错事 |
| 返回 `[cond && [3,3,1]]` 而不用 `lib` | `cond` 为假时数组里有 `false`，这一步出错 |
| 用全局变量计数（「每轮一次」之类） | 下次调用读不到；这一版接口做不了，告诉用户 |
| 代理卡编号和发指令的卡不同前缀 | 放不出代理卡 |
| 把 `lib/card-lib.js` 拷进包里以为会用到 | 游戏只用自带那份；多一个文件还会改变包的哈希 |

## 6. JSON 卡（接口 2）

### 6.1 先读

1. [docs/json-cards.md](docs/json-cards.md)：卡面 `def`、规则 `meta`、能力、步骤、表达式、`$名字`、入梦、剧本。
2. 两个例子：[`mods/cards/pod-power-of-the-dreamlands/manifest.json`](mods/cards/pod-power-of-the-dreamlands/manifest.json)（27 张玩家卡，规则源码在同目录 `logic*.py`）、
   [`mods/scenarios/slh-the-legend-of-sleepy-hollow/manifest.json`](mods/scenarios/slh-the-legend-of-sleepy-hollow/manifest.json)（整个剧本）。
   **先在例子里找一张效果相近的卡照着改**，比从零写可靠得多。
3. [docs/manifest.md](docs/manifest.md) §2.1b、§6：JSON 卡的字段和包的指纹。

### 6.2 硬规矩

- manifest 写 `"api": 2`；卡写 `"kind": "json"` 和 `type`（`asset` `event` `skill` `enemy` `treachery` `location` `act` `agenda` `story` `encounterasset` `investigator`）。
- **所有 `{"tag": …}` 都必须是引擎里真有的构造器名**（匹配器、消息、修正、费用、时机）。在例子里找不到、又拿不准的，
  告诉用户「这个写法要去引擎源码（ArkhamHorror 的 `Arkham.Matcher` / `Arkham.Message` / `Arkham.Modifier`）里确认」，不要编一个看起来像的名字。
  部分错误会在安装或执行时报出，部分写法可能不会生效。先查字段路径，再验证实际效果。
- 只用 json-cards.md 和对应版本 docs/dev 接口说明里列出的步骤键（`query` `let` `if` `choose` `chooseFrom` `fight` `push` `dream` ……），不要发明新键。
- 规则里引用卡号要加 `c`：`"c:前缀:001"`。步骤里的「你」写 `{"tag": "InvestigatorWithId", "contents": "$iid"}`，不要写 `{"tag": "You"}`（那是「当前行动的调查员」）。
- 要显示给玩家的字写成 `"$mod.<包名>.<键>"`，中英文放 `text.json`；卡面文字放 `front`。
- 随机用 `random` 步骤或 `query` 的 `"mode": "random"`，不要自己算。
- 卡面文字、卡图同 §1「内容」：不复制官方卡的卡图、卡文。

### 6.3 交付物

```
<包名>/
  manifest.json    "api": 2，卡带 def / meta / front / catalog
  text.json        规则里用到的文字
  ai.json          可选
```

再给用户：每张卡「卡文的每一句 → 哪个能力 / 步骤」的对照，和一份「在游戏里要打到的情况」清单（成功、失败、没有目标、到上限……），先用 tools/check-dev.py 联查，再用 [devkit](devkit/README.md) 验证登记。未实际测试的场景写明未测。

### 6.4 检查清单

- [ ] manifest 用 schema 校验通过；`"api": 2`；每张 JSON 卡有 `kind` `type` `name`。
- [ ] 每个 `tag` 都在例子或引擎源码里见过；每个步骤键都在 json-cards.md 里。
- [ ] 卡号引用带 `c`；`$iid` / `$id` / 绑定名拼写一致。
- [ ] `text.json` 里有每个 `$mod.<包名>.…` 用到的键，中英文都有。
- [ ] 调查员：`front` 和 `catalog` 的 `deck_options`、`deck_requirements` 一模一样；`catalog` 有 `"parallel": false`；签名卡两处都有 `restrictions`；能力的 `criteria` 用 `Self`。
- [ ] 剧本：`chaosBag` 四个难度都有；`resolutions` 每个结局都有；`setup.encounterDeck` 的卡号都在 `cards` 里。
- [ ] 提醒用户：改了规则再发新版，用旧版存的档会打不开，除非把旧版指纹写进 `compatSha256`（[docs/manifest.md](docs/manifest.md) §6）。

