# mod 接口更新记录

按游戏版本记 mod 能做什么、写法有什么变化。

## devkit-20261228.3 · 直接伤害与直接恐惧的分配

[Windows x64 核心](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/releases/download/devkit-20261228.3/arkham_core.dll) · [同版源码](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/tree/devkit-20261228.3) · [验证方法](devkit/README.md)

本次开发工具预发布新增 **hooks-v44**，继续使用 `api: 2`。请将加载器、规则核心和 `core.json` 配套使用，并保留正式游戏的安装目录。

- 新增 `assignDirectDamageToInvestigator` 和 `assignDirectHorrorToInvestigator`。作者可以分别指定哪些调查员能承受直接伤害或直接恐惧。普通分配与创伤规则保持不变。
- [作者说明](docs/dev/MOD-DIRECT-ASSIGNMENT.md)和[安全绳示例](examples/hooks-v44/manifest.json)演示同地限制、目标绑定和两类修正的独立使用。
- 清单校验和加载器会检查显式声明、兼容性及接收者参数。项目仍可使用 [hooks-v43 共享使用标记与敌人弃置替代](docs/dev/MOD-PRINTED-ABILITY-USES.md)。

核心标识为 `b73f0b66`。唯一附件是 Windows x64 的 `arkham_core.dll`，487,319,040 字节，SHA-256 为 `d430d4d26792778aa8b9a399975880280f0adc5de1f949fbfd8628f86bc64f5f`。

## devkit-20261228.2 · 支援共享标记与敌人弃置替代

[Windows x64 核心](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/releases/download/devkit-20261228.2/arkham_core.dll) · [同版源码](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/tree/devkit-20261228.2) · [验证方法](devkit/README.md)

本次预发布供 Mod 作者开发和测试，沿用 `api: 2`，支持 BuildQL v1 和 hooks-v1 至 hooks-v43。请搭配同版加载器和 `core.json` 使用，保留正式游戏的安装目录。

- **共享使用标记**。支援可以为其他支援的牌面启动能力支付指定类型的标记。行动、资源和横置等费用仍要支付。[规则与限制](docs/dev/MOD-PRINTED-ABILITY-USES.md) · [备用电池与便携发电机](examples/hooks-v43/manifest.json)
- **敌人弃置替代**。需要替代弃置的敌人可单独启用 `batchEnemyDiscard`，在弃置前取消当前批次并执行替代效果。未启用的敌人保持原结算顺序。
- **社区反馈**。补充[只读动态计数](docs/dev/MOD-DISPLAY-COUNTER.md)和[按密谋读取毁灭](docs/dev/MOD-AGENDA-TOTALS.md)的示例，覆盖 #3 和 #4。本版也包含 #5 的修复，对敌人、地点、诡计及场上事件逐项应用 `IgnoreDoomOnThis`，保留牌面标记数量。
- **本地验证**。将附件保存为 `devkit/runtime/arkham_core.dll`，在同版源码根目录运行 `python -B devkit/verify.py examples`。牌桌显示和交互需要配套客户端。

核心标识为 `9f5d39f5`。附件大小为 487,303,168 字节，SHA-256 为 `4252817e8b6955270f4b2cf59c37b483415eaf80650027c286acc41e21dc0a61`。

## devkit-20261228.1 · 独立开发核心与作者工具

[Windows x64 核心](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/releases/download/devkit-20261228.1/arkham_core.dll) · [同版源码](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/tree/devkit-20261228.1) · [验证方法](devkit/README.md)

新版本继续使用 `api: 2`，功能清单包含 BuildQL v1 和 hooks-v1 至 hooks-v42。使用随附的加载器和 core.json。这个版本供 Mod 开发和测试，请勿替换正式游戏中的核心。

- **组牌职阶复用**。使用 `faction_ref` 让两条规则共用一次选择，例如所选职阶 0–2 级、同职阶 3–5 级最多 5 张。可与文字条件及中立牌并用。[完整卡背写法](docs/dev/MOD-FACTION-REF.md)
- **卡牌打出条件**。支持在事件或支援的 `def.criteria` 中写同地人数，能与已有条件组合。[示例事件](examples/hooks-v41/)消耗 1 资源，只有打出者所在地点至少有 3 名调查员时才能打出。[简写、通用人数条件及兼容写法](docs/dev/MOD-PLAY-CRITERIA.md)
- **费用替代**。调查员可在发动能力或打出卡牌时，按每轮次数选择视为已支付。行动、资源、线索与移出游戏费用照付。支持在场支援、地点、密谋、场景、诡计、敌人的能力。额外费用可以写在对应能力的 `additionalCosts` 中。[支付记录与旧印追加次数](docs/dev/MOD-TREAT-COSTS-AS-PAID.md)
- **兼容性**。修复以横置支援为附加费用打出卡牌时，费用已经支付却无法入场的问题。同步开发版加载器、同地人数和费用校验，保留多包重号检查。中间版本还包括按密谋读取有效毁灭（hooks-v28）与按玩家顺序查询调查员（hooks-v39）等能力。完整可声明功能名见[清单](devkit/runtime/core.json)。
- **使用方法**。下载核心到同版仓库的 `devkit/runtime/arkham_core.dll` 后在根目录运行 `python -B devkit/verify.py examples`。旧版客户端不能通过单换核心获得全部新写法。

核心标识为 `880ccf8a`。附件大小为 487,276,032 字节，SHA-256 为 `f8ed57b3398b827a35eb30c34edaf5e36ae99869bae2b395dde9161ffe91b8e6`。

## 1.0.4 · Mod 开发工具（2026-12-24）

[下载 Windows x64 规则核心](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/releases/download/devkit-1.0.4/arkham_core.dll) · [获取同版工具源码](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/tree/devkit-1.0.4) · [作者指南](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/blob/devkit-1.0.4/docs/dev/README.md)

本次提供与游戏 1.0.4 配套的开发工具。使用 `api: 2`，按需声明 `requiresFeatures`。原有包不必为这次更新改写。请将 DLL 放到**同版工具**的 `devkit/runtime/`，不要覆盖游戏文件。使用 .NET 8 SDK 和 64 位 Python 3.10+ 在仓库根目录运行 `python -B devkit/verify.py examples`。

- **hooks-v4** 支持优势与劣势、专注、随经验提高可选等级、不占牌组张数、入牌库和混乱袋时机等。[调查优势示例](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/tree/devkit-1.0.4/examples/hooks-v4)
- **hooks-v5** 支持取消击败、生命和神智保底、改变敌人生成地点、放逐改移除、禁止基础弱点、幕间花费经验、独立牌组、跨局记录、限定经验、本局交换卡牌，以及按定制和禁卡表文字筛卡。[免于击败示例](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/tree/devkit-1.0.4/examples/hooks-v5)
- **前端** 支持自制调查员平行正背面及头像裁切焦点 `portraitFocus`。构造器速查更新到 655 个消息、485 个修正。
- **离线检查** 合入 [PR #1](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/pull/1) 的多包 ID 和卡号查重。新增脚本文件、头像及新版功能检查。静态检查通过后仍要验证真实加载和局内结算。

核心标识为 `f7f8304f`。附件大小为 484,326,400 字节，SHA-256 为 `cfa9a8493ae6237e5756273d94d65227562919a5752feb4f48ebe3bb1ef374b5`。

## 1.0.3 · 正式版

正式版已支持同卡 JSON 与 Wasm、BuildQL、hooks-v1 至 v3 的组牌和调查员规则。原 dev-20261222.1 的版本号和下载保留供复现。开发工具版本与游戏版本请按对应说明配套使用。

## dev-20261222.1（开发版）

保持接口 2。请使用配套开发版客户端与规则核心。旧包可继续使用，依赖下面功能的新包请保留 `dev:true`。正式版 1.0.2 不含这些扩展。

- [调查员新能力](docs/dev/MOD-RULES-V3.md)支持玩家卡独处判定、战斗成功弃置匹配的场上诡计、从主牌组选择直觉牌库，以及代替他人进行遭遇诡计的非行动检定。
- [额外牌库](examples/hooks-v3/manifest.json)可按类型、印刷特性筛牌，设置数量和折扣。工坊保留副本及原始卡号，选中的牌仍计入原牌组。
- [作者工具](docs/dev/README.md)新增功能依赖、清单自检、同包 Wasm SDK 和[构造器索引](docs/dev/MOD-CONSTRUCTORS.md)。

### 同步收录的开发版改动

| 开发版本 | 已增加的能力 |
| --- | --- |
| dev-20261221.4 | [特性、关键词、换槽及能力费用豁免](docs/dev/MOD-RULES-V2.md) |
| dev-20261221.3 | [BuildQL 组牌、伤害和恐惧、费用、特性、关键词、槽位](docs/dev/MOD-RULES-V1.md) |
| dev-20261221.2 | [同一张 JSON 卡可调用同包 Wasm](docs/dev/MOD-JSON-WASM.md)，可定位到包、卡号、槽位、模式和错误项 |
| dev-20261221.1 | [翻面与同名牌张数](docs/dev/MOD-FLIP-COPIES.md)、[独立创伤与结局免疫、卡文筛选、使魔、载具、声明卡牌](docs/dev/MOD-INVESTIGATOR-EXTENSIONS.md) |

## 1.0.1

### 调查员
- JSON 卡的 `type` 可以写 `"investigator"`：属性、能力、远古印记、额外准备、牌库构建规则、签名卡。写法见 [docs/json-cards.md](docs/json-cards.md) §11，例子见 [`examples/investigator-pack/`](examples/investigator-pack/)。
- 新字段 `portrait`：调查员的竖版头像小卡，不算指纹。
- 带调查员的包在 1.0.0 上会被停用，需要先更新游戏。

### 修复
- `catalog` 里没写 `"encounter_code": null` 的玩家卡，现在也算进牌组张数。要让 1.0.0 的玩家也能用，仍然建议写上。
- mod 调查员漏写 `"parallel"` 时按 `false` 算，不会再让所有牌组校验失败。

### 入梦
- 入梦使用时算「打出」：会触发「你打出一张卡牌后」，受「不能打出」的限制。
- 翻开时支援算「进场」，事件直接结算，都不算再次打出。
- 可以「如同在手牌中」打出的卡牌（比如牌库顶的牌）也可以入梦。

### 本仓库
- 新增示例调查员包 `examples/investigator-pack/`。
- 幻梦之力同步成 1.0.1 自带的那份：卡面文字里的卡名去掉方括号；旧指纹写进 `compatSha256`，1.0.0 的存档照常能读。

## 1.0.0 已知问题（1.0.1 已修）

- 规则核心只把 `catalog` 里写了 `"encounter_code": null` 的卡算进牌组张数。没写的 mod 玩家卡，工坊显示 30/30，开局却被算成 29 张、开不了局。**现在请在每张能进牌组的卡的 `catalog` 里写上 `"encounter_code": null`**（[docs/manifest.md](docs/manifest.md) §4）；1.0.1 起不写也照常计数。

## 1.0.0

### 接口 2 正式可用
- **JSON 卡语言**：卡和剧本的规则写成 JSON，由规则核心直接执行（[docs/json-cards.md](docs/json-cards.md)）。
  能写的卡型：支援、事件、技能、敌人、诡计、地点、场景、密谋、剧情、剧本里的故事支援；还有整个剧本（开局、混沌袋、混沌标记效果、结局）。调查员还不支持。
- **C → wasm**：JSON 说不出来的效果用 C 写（[docs/wasm.md](docs/wasm.md)）；公用库 `ahstd.wasm` 游戏自带。
- 以前这些只在开发版能用；JavaScript 写法（接口 1）照旧。

### 六个平台都能装
- Windows、Linux、Mac、安卓（鸿蒙）、iOS 的 设置 → Mod 页都能「从 zip 安装」。
- 安卓用系统文件选择器；iOS 先用「文件」App 把 zip 放进本游戏的文件夹。手机上装完要退出游戏再打开。
- 标了 `"dev": true` 的包正式版也读。

### 包的指纹只算规则
- 指纹以 `rules-` 开头，只算交给规则核心的东西。改卡图、音效、包名、简介、版本号、`text.json`、`front`，旧存档照样能读，联机也不再报 mod 不同。
- 新字段 `compatSha256`：写上规则没变的旧版本指纹，用旧版存的档也能读。游戏会自动加上按旧算法算的整包哈希。
- 见 [docs/manifest.md](docs/manifest.md) §6。

### 剧本
- `endings`：剧本自己的结局图，结局故事页和结束页用它。
- `reference`：冒险参考卡，牌桌左上角剧本名悬停或点开看，能翻背面。只给界面，不算指纹。
- 自制剧本的遭遇卡在「抽到时」响应窗口前先翻开大图；卡表没写 `encounter_code` 的按神话阵营认作遭遇卡。
- 自制剧本的弱点不会被抽成随机基础弱点。

### 入梦（梦境X）
- 规则核心自带入梦规则：卡的 `meta` 写 `"dreaming": X` 即可。
- 6 个新步骤：`dream` `removeDream` `moveDream` `placeDream` `flipFacedown` `playDreaming`。
- 游戏自带「幻梦之力」包（27 张入梦卡），规则源码见 [`mods/cards/pod-power-of-the-dreamlands/`](mods/cards/pod-power-of-the-dreamlands/)。
- 牌桌上入梦中的卡牌放在单独的「梦境区」。

### 出错处理
- 安装和启动时逐张检查卡牌；有问题的包单独停用，Mod 页写明原因（「不兼容，已停用：…」），别的包照常。
- 读缺 mod 的存档时提示缺的是哪个包；继续一局缺 mod 的游戏时，提示怎么恢复，然后回主菜单。

### 显示
- Mod 页显示包名（manifest 新字段 `name`）；游戏自带的包标「自带，不能卸载」。
- 卡牌筛选里 mod 系列显示包名。
- mod 卡的小卡显示检定图标（`front` 的 `skill_*` 也算）。
- 图鉴收录自制战役、自制剧本和自制玩家卡。

### 本仓库
- 新文档 [docs/json-cards.md](docs/json-cards.md)、[docs/wasm.md](docs/wasm.md)；manifest 说明和 schema 补上接口 2 的字段。
- 睡谷传说 mod 更新到 0.4.2（冒险参考卡），`gen.py` 不依赖游戏仓库也能跑；新增幻梦之力完整包（manifest、文字、卡图、生成器）。

## 12-15（首次发布）

- 接口 1：JavaScript 脚本写支援卡和代理卡；前端动效 `fx`；AI 提示 `ai.json`；只有电脑版能装。
