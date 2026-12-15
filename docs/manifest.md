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
| `api` | 整数 | 否（默认 `1`） | 要的接口版本。JavaScript 脚本卡写 `1`。比游戏或规则核心支持的新，整个包不装 |
| `lib` | 布尔 | 否（默认 `false`） | `true` = 卡脚本前先加载游戏自带的公用函数库，脚本里能用 `lib.*`（见 [script-api.md](script-api.md) §6） |
| `about` | 字符串，或 `{"zh": …, "en": …}` | 否 | 一两句介绍，显示在设置 → Mod 和安装确认框里（列表里超过 90 个字会截断） |
| `dev` | 布尔 | 否 | `true` = 只在游戏的开发版里装。**发给玩家的包不要写** |
| `cards` | 数组 | 是 | 卡，见 §2 |
| `wasm` | 字符串 | 否 | 只给 `"api": 2` 的包，见 [script-api.md](script-api.md) §8（预览，这一版不建议用） |
| `scenarios` | — | — | mod 剧本：**这一版还不支持，不要写** |

不认识的字段会被忽略。

---

## 2. 卡（`cards` 里每一项）

### 2.1 规则核心用的卡面

这几项交给规则核心登记。拼错（比如职阶写成 `Mystic `、槽位写成 `hands`）会让核心拒绝登记，**所有 mod 的卡都不生效**，所以照下表写。

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `code` | 字符串 | 是 | 卡号，写成 `:前缀:三位编号`，如 `:myfirst:001`。前缀建议和包名一样或相近，别和别人、和游戏里已有的卡重复。编号 001–999 |
| `kind` | 字符串 | 否（默认 `"asset"`） | `"asset"` 支援卡；`"proxy"` 代理卡（代表一张面朝下放进游戏区的牌，见 [script-api.md](script-api.md) §7） |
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

### 2.2 界面用的

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `front` | 对象 | 建议写 | 卡牌显示用的数据：中英文名、卡文、特性文字、技能图标数…… 见 §3。没有它，界面上没有中文名和卡文 |
| `art` | 字符串 | 否 | 卡图文件（包内相对路径），整张卡的正面，png / jpg / webp。不写 = 空白卡面，卡文显示在旁边 |
| `artBack` | 字符串 | 否 | 卡背面的图（双面卡才要） |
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
| `encounter_code` | `"myfirst-proxy"` | **只给代理卡写**，让它不算作玩家自己的牌 |

**卡文写法**：
- 图标：`[action]` `[reaction]` `[fast]` `[free]` `[willpower]` `[intellect]` `[combat]` `[agility]` `[wild]`；加粗用 `<b>…</b>`；换行用 `\n`。
- 每个能力单独一行，以 `[action]`（或 `[fast]`、`[reaction]`）开头。界面按顺序把这些行对应到能力 1、2…，用来给能力按钮起名。
- 用语照游戏里已有卡牌的写法（「攻击」「本次攻击得到+1[combat]」「法术槽位」「手部」等）。

---

## 4. `catalog`（组牌目录）

给规则核心的组牌校验用（ArkhamDB 格式）。**规则相关的文字用英文**（`name`、`traits`）。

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

## 6. 包的哈希（存档、联机靠它）

游戏把包里**所有文件**（`tests/` 文件夹和根目录的 `ai.json` 除外）的内容算成一个哈希；用了 `"lib": true` 的包，游戏自带公用函数库的内容也算进去。

- 存档只记它**实际用到的** mod 包和哈希。读档时哈希不一样（改了卡面、脚本、图、音效、`fx`、`front` 的文字……），就打不开。
- 联机时两边比对已装 mod 的包名和哈希。
- 所以：`tests/` 里放什么、改 `ai.json`，都不影响存档；其他文件改一个字节，旧存档就对不上。
