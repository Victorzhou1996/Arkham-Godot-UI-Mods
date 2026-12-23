# manifest.json

每个 mod 包的根目录必须有 `manifest.json`（UTF-8）。完整示例见 [examples/minimal-pack/manifest.json](../examples/minimal-pack/manifest.json)，
JSON Schema 见 [schemas/manifest.schema.json](../schemas/manifest.schema.json)。

**类型要写对**：`version` 是字符串（`"1"`，不是 `1`），`api` 是整数，`cost` / `level` 是整数。类型不对，整个包装不上。

---

## 1. 包（最外层）

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `id` | 字符串 | 是 | 包名。只能用小写字母、数字、`-`、`_`，以字母或数字开头，最长 40 个字符。装好后就是文件夹名，也写进存档和牌组。不能和别的包重名 |
| `version` | 字符串 | 否（默认 `"0"`） | 版本号，给人看、写进存档和牌组的 mod 清单。发新版时改它 |
| `requiresFeatures` | 字符串数组 | 否 | API 2 的扩展能力。1.0.3 支持 buildql-v1 和 hooks-v1 至 v3，1.0.4 增加 hooks-v4、hooks-v5。详见[作者指南](dev/README.md) |
| `api` | 整数 | 否（默认 `1`） | 要的接口版本：JavaScript 脚本卡写 `1`；JSON 卡、剧本、wasm 写 `2`（1.0.0 起正式版可用）。比游戏或规则核心支持的新，整个包不装 |
| `name` | 字符串，或 `{"zh": …, "en": …}` | 否 | 包的显示名，Mod 页和卡牌筛选里显示（不写就显示 `id`） |
| `lib` | 布尔 | 否（默认 `false`） | `true` = 卡脚本前先加载游戏自带的公用函数库，脚本里能用 `lib.*`（见 [script-api.md](script-api.md) §6） |
| `about` | 字符串，或 `{"zh": …, "en": …}` | 否 | 一两句介绍，显示在设置 → Mod 和安装确认框里（列表里超过 90 个字会截断） |
| `dev` | 布尔 | 否 | 标明是测试包。1.0.0 起正式版也读，不影响能不能装 |
| `compatSha256` | 字符串数组 | 否 | 1.0.0：规则没变的旧版本的指纹，用旧版存的档也能读，见 §6 |
| `cards` | 数组 | 是 | 卡，见 §2 |
| `wasm` | 字符串 | 否 | 只给 `"api": 2` 的包：包里的 `.wasm` 文件，见 [wasm.md](wasm.md) |
| `scenarios` | 数组 | 否 | 只给 `"api": 2` 的包：mod 剧本，见 [json-cards.md](json-cards.md) §10 |

不认识的字段会被忽略。

---

## 2. 卡（`cards` 里每一项）

### 2.1 规则核心用的卡面

这几项交给规则核心登记。拼错（比如职阶写成 `Mystic `、槽位写成 `hands`）会让核心拒绝登记，**所有 mod 的卡都不生效**，所以照下表写。

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `code` | 字符串 | 是 | 卡号，写成 `:前缀:三位编号`，如 `:myfirst:001`。前缀建议和包名一样或相近，别和别人、和游戏里已有的卡重复。编号 001–999 |
| `kind` | 字符串 | 否（默认 `"asset"`） | `"asset"` 支援卡；`"proxy"` 代理卡（代表一张面朝下放进游戏区的牌，见 [script-api.md](script-api.md) §7）；`"json"` JSON 卡（§2.1b） |
| `name` | 字符串 | 是 | **英文**卡名（规则核心内部用）。只能是字符串，不能写 `{"zh","en"}`。中文名写在 `front.name` |
| `script` | 字符串 | 否 | 规则脚本的文件名（包内相对路径），如 `"myfirst-001.js"`。不写 = 没有规则的白板卡（只有卡面数值） |
| `cost` | 整数 | 否 | 费用。不写 = 没有费用（代理卡通常不写） |
| `level` | 整数 | 否 | 等级（经验）。支援卡不写算 0；代理卡不写就是没有等级 |
| `classes` | 字符串数组 | 否 | 职阶：`guardian` `seeker` `rogue` `mystic` `survivor` `neutral`。两个职阶写两项。不写 = 中立 |
| `skills` | 字符串数组 | 否 | 技能图标：`willpower` `intellect` `combat` `agility` `wild`。两个战斗图标就写两次 `"combat"` |
| `traits` | 字符串数组 | 否 | 特性，**英文**，大小写照官方，如 `["Item", "Weapon", "Melee"]`、`["Spell"]`。组牌规则按它匹配 |
| `slots` | 字符串数组 | 否 | 占的槽位：`hand` `arcane` `accessory` `body` `ally` `tarot` `head`。双手就写两次 `"hand"` |
| `unique` | 布尔 | 否 | 独特（卡名前的星号） |
| `catalog` | 对象 | 能放进牌组的卡要 | 组牌目录条目，见 §4。**不写 = 这张卡不能放进牌组**（代理卡不要写） |

### 2.1b JSON 卡（`"kind": "json"`，接口 2）

规则用核心的 JSON 卡语言写的卡，不写上表的 `script` `cost` `level` `classes` `skills` `traits` `slots`，改写：

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `kind` | 字符串 | 是 | `"json"` |
| `type` | 字符串 | 是 | `asset` `event` `skill` `enemy` `treachery` `location` `act` `agenda` `story` `encounterasset`；`investigator`（1.0.1 起，见 [json-cards.md](json-cards.md) §11） |
| `def` | 对象 | 否 | 卡面数据（特性、职阶、费用、图标、槽位、敌人数值……） |
| `meta` | 对象 | 否 | 卡的规则（能力、打出效果、修正……） |

`code`、`name`、`catalog`、§2.2 的界面字段照旧。`def` 和 `meta` 怎么写见 [json-cards.md](json-cards.md)。

### 2.2 界面用的

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `front` | 对象 | 建议写 | 卡牌显示用的数据：中英文名、卡文、特性文字、技能图标数…… 见 §3。没有它，界面上没有中文名和卡文 |
| `art` | 字符串 | 否 | 卡图文件（包内相对路径），整张卡的正面，png / jpg / webp。不写 = 空白卡面，卡文显示在旁边 |
| `artBack` | 字符串 | 否 | 卡背面的图（双面卡才要） |
| `portraitFocus` | 数组 | 否 | 1.0.4 的调查员头像裁切中心，写 `[x,y]`，每项 0 到 1，默认 `[0.5,0.25]`，不影响规则指纹 |
| `portrait` | 字符串 | 否 | 1.0.1 起，只给调查员：竖版头像小卡的图片，牌桌上用。不写就从卡图上裁 |
| `fx` | 对象 | 否 | 动效和音效，见 [fx.md](fx.md)。只给前端，不进规则 |
| `build` | 对象 | 否 | 高级：组牌工坊的条目由 `front` 自动推出来；这里写的字段覆盖推出来的同名字段。一般不用写 |

图片、音效的路径要在包文件夹里面。

---

## 3. `front`（界面显示）

格式同游戏自己的卡表（ArkhamDB 风格的字段名，中文在 `name` / `text` / `traits`，英文在 `real_*`）。
**`front.code` 必须和卡的 `code` 一样。** 建议照示例写全：

| 字段 | 例 | 说明 |
|---|---|---|
| `code` | `":myfirst:001"` | 同卡号 |
| `name` / `real_name` | `"符文短棍"` / `"Runed Baton"` | 中文名 / 英文名（英文界面显示 `real_*`） |
| `text` / `real_text` | 见下 | 卡文 |
| `traits` / `real_traits` | `"道具. 武器. 近战"` / `"Item. Weapon. Melee."` | 特性文字 |
| `type_code` | `"asset"` | 类型 |
| `faction_code` / `faction2_code` | `"mystic"` | 职阶（第二职阶可选） |
| `pack_code` | `"myfirst"` | 系列代号。建议用卡号前缀。组牌工坊把 mod 的系列归到「Mod」下 |
| `xp` / `cost` / `deck_limit` | `0` / `2` / `2` | 等级、费用、每副牌最多几张 |
| `slot` / `real_slot` | `"手部"` / `"Hand"` | 槽位文字；双手写 `"手部 x2"` / `"Hand x2"` |
| `skill_willpower` `skill_intellect` `skill_combat` `skill_agility` `skill_wild` | `1` | 各技能图标个数（0 个就不写） |
| `faction_name` / `type_name` / `pack_name` | `"神秘者"` / `"支援"` / `"My First Mod（自制）"` | 显示用的文字；`pack_name` 建议带「（自制）」 |
| `illustrator` | | 画师（有卡图时） |
| `aliases` | `["c:myfirst:001"]` | 照写：`"c"` + 卡号 |
| `encounter_code` | `"myfirst-proxy"` | **只给代理卡写**，让它不算作玩家自己的牌（这是 `front` 里的；`catalog` 里的见 §4） |

**卡文写法**：
- 图标：`[action]` `[reaction]` `[fast]` `[free]` `[willpower]` `[intellect]` `[combat]` `[agility]` `[wild]`；加粗用 `<b>…</b>`；换行用 `\n`。
- 每个能力单独一行，以 `[action]`（或 `[fast]`、`[reaction]`）开头。界面按顺序把这些行对应到能力 1、2…，用来给能力按钮起名。
- 用语照游戏里已有卡牌的写法（「攻击」「本次攻击得到+1[combat]」「法术槽位」「手部」等）。

---

## 4. `catalog`（组牌目录）

给规则核心的组牌校验用（ArkhamDB 格式）。调查员还要写 `deck_options`、`deck_requirements`、`"parallel": false`，见 [json-cards.md](json-cards.md) §11。**规则相关的文字用英文**（`name`、`traits`）。

| 字段 | 必填 | 说明 |
|---|---|---|
| `code` | 是 | 同卡号 |
| `name` | 是 | 英文名 |
| `type_code` | 是 | `"asset"` |
| `faction_code` / `faction2_code` | 建议 | 职阶 |
| `xp` | 建议 | 等级 |
| `traits` | 建议 | 英文特性文字，句点分隔：`"Item. Weapon. Melee."`（调查员的组牌限制按它匹配） |
| `deck_limit` | 建议 | 每副牌最多几张 |
| `quantity` | 否 | 组牌工坊认为你拥有几张；不写用 `deck_limit` |
| `pack_code` | 建议 | 同 `front.pack_code` |
| `encounter_code` | **是，写 `null`** | 表示这是玩家卡。1.0.0 的规则核心只把写了 `"encounter_code": null` 的卡算进牌组张数：不写的话，组牌工坊显示 30/30，开局时核心却算成 29 张、拦住不让开（1.0.1 起不写也照常计数，写上没坏处）。加这一行会改包的指纹，已经发过的包见 §6 |
| `cost`、`text`、`real_slot`、`official` | 否 | 参考信息；`official` 写 `false` |

---

## 5. 限制汇总

| 项目 | 限制 |
|---|---|
| 包名 | `^[a-z0-9][a-z0-9_-]{0,39}$`；不能和游戏自带的包、已装的别的包重名（装同名包 = 替换旧版本） |
| 卡号 | `:前缀:编号`；不能和游戏里已有的卡、别的 mod 的卡重复 |
| zip | 最多 5000 个文件；解压后最多 256 MB；不能有绝对路径、`..`、带 `:` 的路径；`manifest.json` 在最外层，或在唯一的一个文件夹里；一个 zip 只装一个 mod |
| 音效文件 | 包内，`.ogg` / `.wav`，每个最多 1 MB |
| `fx.text` | 最多 12 个字，多的截掉 |
| 脚本 | 见 [script-api.md](script-api.md) §5 |

## 6. 包的指纹（存档、联机靠它）

1.0.0 起，指纹只算**交给规则核心的东西**（指纹以 `rules-` 开头）：

| 算进指纹 | 不算 |
|---|---|
| 卡的规则字段（`code` `kind` `name` `type` `def` `meta` `cost` `level` `classes` `skills` `traits` `slots` `catalog`…，去掉卡图路径） | 包名 `name`、简介 `about`、`version`、作者 |
| 剧本数据（去掉 `cover`、`endings`、`reference`） | 卡图、结局图、冒险参考卡、音效 |
| 脚本 `.js`、`.wasm`；用了 `"lib": true` 时游戏自带的公用库 | `front`、`build`、`fx`、`text.json`、`ai.json`、`tests/` |

- 存档只记它**实际用到的** mod 包和指纹。读档时指纹不一样（改了规则），就提示缺 mod、打不开；改右边那一栏的东西，旧存档照样能读。
- 联机时两边比对已装 mod 的包名和指纹。
- **`compatSha256`**：改过规则、但你确认旧版本存的档在新版下也没问题时，把旧版本的指纹写进这个数组，用旧版存的档就也能读。
  游戏还会自动加上这个文件夹按 1.0.0 以前的算法算出的整包哈希：包里的文件和当时一模一样时，1.0.0 以前存的档不用写也能读；改过卡图之类再发新版，就把旧版的整包哈希写进来。
