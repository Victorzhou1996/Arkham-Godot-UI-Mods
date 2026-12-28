# 诡镇奇谈 Mod 制作说明

给「诡镇奇谈」（非官方的《诡镇奇谈卡牌版》客户端）做 mod 的说明、接口和示例。
本仓库有说明文档、接口描述、公用函数库、示例包，以及两个完整的 mod 例子（`mods/`：睡谷传说剧本、幻梦之力玩家卡）；不含游戏本体。

> English: this repository documents how to write mods (cards and scenarios) for 诡镇奇谈, an unofficial Arkham Horror LCG client.
> The docs are in Chinese; the schemas, code and examples are language-neutral.

**开发工具 devkit-20261228.2** 新增[支援共享使用标记与敌人弃置替代](docs/dev/MOD-PRINTED-ABILITY-USES.md)，补充[按密谋读取毁灭](docs/dev/MOD-AGENDA-TOTALS.md)和[支援动态计数](docs/dev/MOD-DISPLAY-COUNTER.md)的写法。继续支持 [组牌职阶复用](docs/dev/MOD-FACTION-REF.md)、[同地人数条件](docs/dev/MOD-PLAY-CRITERIA.md) 和 [费用替代](docs/dev/MOD-TREAT-COSTS-AS-PAID.md)。请从[作者指南](docs/dev/README.md)开始。[开发工具和 DLL 下载说明](devkit/README.md)包含从清单到核心登记的验证步骤。只安装玩家自制包时，使用游戏内的 ZIP 安装功能即可。

| 游戏版本 | 新增能力 | 示例 |
| --- | --- | --- |
| 1.0.3 | [同卡 JSON + Wasm](docs/dev/MOD-JSON-WASM.md)、BuildQL、hooks-v1 至 v3 | [额外牌库调查员](examples/hooks-v3/) |
| 1.0.4 | [hooks-v4](docs/dev/MOD-RULES-V4.md) 的优势、专注和动态组牌等级 | [校准透镜](examples/hooks-v4/) |
| 1.0.4 | [hooks-v5](docs/dev/MOD-RULES-V5.md) 的免于击败、幕间、独立牌组和跨局记录 | [断裂护符](examples/hooks-v5/) |

使用游戏 1.0.4 的作者可取回[对应版本的工具和说明](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/tree/devkit-1.0.4)。本次开发工具独立编号，旧客户端可能无法识别新包。

新写法继续使用 `api: 2`。按包实际需要声明功能，详见[版本记录](CHANGELOG.md)。

---

## 1. mod 是什么

一个 mod 是一个文件夹（打成 zip 分发），里面有：

| 文件 | 必须 | 内容 |
|---|---|---|
| `manifest.json` | 是 | 包名、版本、接口版本；每张卡的卡面数据和规则；剧本 |
| `text.json` | 否 | 规则里用到的中英文文字（按钮、选项、剧情） |
| `<卡>.js` / `<包>.wasm` | 看写法 | 用 JavaScript 或 C 写的规则 |
| `ai.json` | 否 | 给游戏内 AI 的提示：这张卡大概怎么用 |
| 图片 | 否 | 卡图（整张卡面）、结局图，png / jpg / webp |
| 音效 | 否 | `.ogg` / `.wav`，每个不超过 1 MB，给 `fx` 用 |

### 三种写法

| 写法 | 接口 | 适合 | 说明 |
|---|---|---|---|
| **JSON 卡语言** | 2 | **首选**：玩家卡（支援、事件、技能）、遭遇卡、整个剧本 | 规则写成 JSON，由规则核心直接执行，能说的和官方卡几乎一样多。见 [docs/json-cards.md](docs/json-cards.md) |
| C → wasm | 2 | JSON 说不出来的支援卡效果 | 见 [docs/wasm.md](docs/wasm.md) |
| JavaScript | 1 | 只加值、加槽位的简单支援卡 | 见 [docs/script-api.md](docs/script-api.md) |

不管哪种写法，结算都由规则核心做，所以联机、撤回、存档、回放都照常。

### 能做的

- **玩家卡**：支援、事件、技能，含「梦境X」（入梦）。卡面写在 manifest 里，组牌工坊能搜到、能放进牌组、能验证。
- **调查员**（1.0.1 起）：属性、能力、远古印记、牌库构建规则、签名卡、头像小卡。见 [docs/json-cards.md](docs/json-cards.md) §11。
- **剧本**：地点、敌人、诡计、场景、密谋、混沌标记、开局、结局（可以带自己的结局图和冒险参考卡）。
- **前端动效**：从游戏现成的几种效果和音效里选，在卡入场、离场、横置、重置、用能力时播放（`fx`，[docs/fx.md](docs/fx.md)）。
- **AI 提示**（`ai.json`，[docs/ai-hints.md](docs/ai-hints.md)）。

### 不能做的

- 不能带任何前端代码（C#、GDScript、场景、着色器），不能改界面。
- 规则只能用文档里写的写法；没有的，这一版做不到，不要硬凑。
- 不能用随机数（要随机用 JSON 的 `random` 步骤，由核心来抽）、时间、文件、网络。

---

## 2. 快速上手

1. **选写法、找例子复制**：
   - JSON 玩家卡：[`mods/cards/pod-power-of-the-dreamlands/`](mods/cards/pod-power-of-the-dreamlands/) 的 `manifest.json` 里找一张效果相近的卡（规则源码在同目录 `logic*.py`）；
   - 调查员：[`examples/investigator-pack/`](examples/investigator-pack/)；
   - JSON 剧本：[`mods/scenarios/slh-the-legend-of-sleepy-hollow/`](mods/scenarios/slh-the-legend-of-sleepy-hollow/)；
   - JavaScript 支援卡：[`examples/minimal-pack/`](examples/minimal-pack/)。
2. **改 manifest.json**：换包名 `id`、卡号（`:你的前缀:001`）、卡面数据。字段见 [docs/manifest.md](docs/manifest.md)，写完用 [schemas/manifest.schema.json](schemas/manifest.schema.json) 校验。
3. **写规则**：JSON 见 [docs/json-cards.md](docs/json-cards.md)；JavaScript 可以先不开游戏自查：
   ```
   node tools/selftest.mjs <你的包文件夹> <卡号> <事件号> [事实,...]
   ```
4. **打 zip**：压整个文件夹，或者只压里面的文件。`manifest.json` 要在 zip 最外层，或者在 zip 里唯一的一个文件夹里。
5. **装**：游戏里 设置 → Mod → 从 zip 安装… → 确认 → 重启游戏。各平台见下。
6. **测**：组牌工坊搜你的卡，放进牌组开一局；剧本从剧本列表开。出问题看 [docs/testing.md](docs/testing.md)。

### 各平台怎么装（1.0.0 起六个平台都能装）

| 平台 | 怎么选 zip | 装完 |
|---|---|---|
| Windows / Linux / Mac | 设置 → Mod → 从 zip 安装…，在弹出的窗口里选 | 点「立即重启」 |
| 安卓 / 鸿蒙 | 同上，用系统的文件选择器选 | 点「退出游戏」，再打开 |
| iOS | 先用「文件」App 把 zip 放进「我的 iPhone」里本游戏的文件夹；游戏里的选择器只能看到这个文件夹 | 退出游戏再打开 |

装上、卸载、开关 mod，都要**重启游戏**才生效。

---

## 3. 已做好的 mod

源码在 [`mods/`](mods/)，按类型分：[`mods/cards/`](mods/cards/)（卡牌）、[`mods/scenarios/`](mods/scenarios/)（剧本）。C 写卡用的头文件和编译脚本在 [`sdk/`](sdk/)。

| 包 | 写法 | 说明 |
|---|---|---|
| [睡谷传说 `slh`](mods/scenarios/slh-the-legend-of-sleepy-hollow/) | JSON 剧本 | 整个剧本，含结局图、冒险参考卡 |
| [幻梦之力 `pod`](mods/cards/pod-power-of-the-dreamlands/) | JSON 玩家卡 | 27 张入梦卡的完整包（游戏自带的就是这个包） |
| [咏春棍 5 级 `yc5`](mods/cards/yc5-dragon-pole-lv5/) | C → wasm | [玩家自制卡牌](mods/README.md#玩家自制卡牌)中的支援卡 |
| [示例调查员 `myinv`](examples/investigator-pack/) | JSON 调查员 | 一名调查员和一张签名支援，要游戏 1.0.1 |
| [示例 `my-first-mod`](examples/minimal-pack/) | JavaScript | 最小的能装上的包 |

---

## 4. 文档

| 文件 | 内容 |
|---|---|
| [docs/json-cards.md](docs/json-cards.md) | **JSON 卡语言**：卡面、能力、步骤、表达式、入梦、剧本、调查员 |
| [docs/wasm.md](docs/wasm.md) | 用 C 写卡、编成 wasm |
| [docs/manifest.md](docs/manifest.md) | `manifest.json` 每个字段：必填、类型、限制；包的指纹 |
| [docs/script-api.md](docs/script-api.md) | JavaScript 脚本接口（接口 1）：事件、事实、指令、公用函数库 `lib` |
| [docs/fx.md](docs/fx.md) | 动效和音效 `fx` |
| [docs/ai-hints.md](docs/ai-hints.md) | `ai.json` 格式 |
| [docs/testing.md](docs/testing.md) | 怎么装、怎么测、日志怎么看、常见报错 |
| [schemas/manifest.schema.json](schemas/manifest.schema.json) | manifest 的 JSON Schema（编辑器里可以直接校验） |
| [lib/card-lib.js](lib/card-lib.js) | JavaScript 公用函数库（游戏里自带同一份） |
| [tools/selftest.mjs](tools/selftest.mjs) | 不开游戏问一张 JavaScript 卡 |
| [sdk/](sdk/) | C 写卡的头文件、公用库源码、编译脚本 |
| [AGENTS.md](AGENTS.md) | 让 AI 助手（Claude、GPT 等）帮你写 mod 时，先让它读这个 |
| [CHANGELOG.md](CHANGELOG.md) | 每个游戏版本 mod 接口改了什么 |

---

## 5. 发布前要知道的

- **卡号定了就别改。** 玩家的牌组、存档里记的是卡号。
- **改规则会让旧存档打不开；改别的不会。** 1.0.0 起包的指纹只算交给规则核心的东西：改卡图、音效、包名、简介、版本号、`text.json`、卡面 `front`，旧存档照样能读；
  改了规则（`def`、`meta`、剧本、脚本、wasm、`catalog`），用过这个包的存档会提示缺 mod。规则没变坏的话，可以把旧版指纹写进 `compatSha256`，见 [docs/manifest.md](docs/manifest.md) §6。
- 用了 mod 卡的牌组只能在装了同一个 mod 的诡镇奇谈里打开；ArkhamDB 等网站不认。
- 联机时以主持人为准；对方没装同样的 mod 会收到提示。双方最好装同一个 zip。
- 不要用官方卡图、官方卡文或别人的作品，除非你有授权。卡面上标「自制」。

---

## 6. 最近更新

### 1.0.3 与 1.0.4

[完整更新说明](CHANGELOG.md)列出版本差异。可先用 [check-dev.py](tools/check-dev.py) 把计划同时启用的包一起检查，再用配套的开发工具验证核心登记。

### 1.0.1

- **可以做自己的调查员**：`"type": "investigator"`，例子见 [`examples/investigator-pack/`](examples/investigator-pack/)。
- `catalog` 里没写 `"encounter_code": null` 的玩家卡，也照常算进牌组张数。
- **入梦**使用时算「打出」，翻开时算「进场」；「如同在手牌中」的卡牌也可以入梦。
- 幻梦之力卡面文字里的卡名去掉了方括号，1.0.0 的存档照常能读。

### 1.0.0

- **接口 2 正式可用**：JSON 卡语言（玩家卡、遭遇卡、剧本）和 C → wasm。以前这些只在开发版有。
- **六个平台都能装 mod**：Windows、Linux、Mac、安卓、iOS。
- **包的指纹只算规则**：改卡图、文字、版本号不再让旧存档打不开；新字段 `compatSha256`。
- **剧本**：`endings`（自己的结局图）、`reference`（冒险参考卡）。
- **入梦**：规则核心自带「梦境X」规则和 6 个入梦步骤，任何 mod 都能用。
- **出错处理**：安装和启动时逐张检查，有问题的包单独停用并写明原因；缺 mod 的存档会提示缺哪个包。
- 显示：Mod 页和卡牌筛选显示包名；mod 小卡显示检定图标；图鉴收录自制卡和自制剧本。

详细见 [CHANGELOG.md](CHANGELOG.md)。

---

## 7. 让 AI 帮你写

把本仓库给 AI 助手，让它先读 [AGENTS.md](AGENTS.md)。里面写了它必须守的规矩、准确的格式和检查清单。
AI 写完以后，用 schema 校验、（JavaScript 卡）用 `tools/selftest.mjs` 自查，再装进游戏实际打一局。

---

## 许可

本仓库的文档、示例和代码以 [MIT 许可证](LICENSE) 发布。
