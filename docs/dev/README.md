# Mod 作者指南 · devkit-20261228.3

开发版与正式版独立编号。这里提供 Mod 文档、示例、SDK 源码和自检工具，不含游戏本体。模式仍为 `api: 2`。使用前请核对[devkit 目录](../../devkit/)中的开发版本说明及本机 `runtime/core.json`。搭配相同版本的前端、卡表和规则核心。旧前端可能跳过新字段，单独替换规则 DLL 无法验证工坊、加载器和牌桌。

1.0.3 支持 BuildQL、hooks-v1 至 v3 和 JSON 调用 Wasm。1.0.4 增加 hooks-v4 和 v5。新包在 manifest 顶层声明所用功能，例如调查优势示例的 `"requiresFeatures":["hooks-v1","hooks-v4"]`。使用新规则前先确认整套客户端支持这些功能。

## 新增写法

- [直接伤害和直接恐惧](MOD-DIRECT-ASSIGNMENT.md)介绍 hooks-v44。[安全绳示例](../../examples/hooks-v44/)演示如何让同地的其他调查员承担直接伤害或直接恐惧。
- [共享使用标记与敌人弃置替代](MOD-PRINTED-ABILITY-USES.md)介绍 hooks-v43。[两张支援示例](../../examples/hooks-v43/)演示怎样让一张支援支付另一张支援的充能费用。
- [按密谋读取毁灭](MOD-AGENDA-TOTALS.md)和[支援动态计数](MOD-DISPLAY-COUNTER.md)说明怎么区分实际总数、非密谋贡献和卡面显示值。
- [组牌职阶复用](MOD-FACTION-REF.md)演示如何用 hooks-v42 让多个等级范围共用一次选择并分别限张。
- [打出条件](MOD-PLAY-CRITERIA.md)和[同地人数测试包](../../examples/hooks-v41/)演示如何在卡牌自己的 `def.criteria` 中写“同地至少三人”。新写法需要 hooks-v41。
- [视为已支付](MOD-TREAT-COSTS-AS-PAID.md)说明调查员的每轮次数、旧印追加和支付记录。调查员入口使用 hooks-v40，每条能力的 `additionalCosts` 使用 hooks-v41。
- 这个工具的功能清单从 hooks-v1 到 hooks-v44。旧文档及构造器表保留原版本范围，未列出所有中间版本的字段。按[更新记录](../../CHANGELOG.md)核对新旧版本，离线脚本仅做部分静态检查。

## 可以从原版玩家卡导出能力吗？

原版玩家卡的能力由规则核心中的原生脚本实现，没有可直接导出的 JSON `meta._abilities`。制作类似效果时，请参考[调查员示例](../../examples/hooks-v3/manifest.json)，在自制卡的 `meta._abilities` 中写出能力的时机、条件、费用和效果。复制卡名、卡文或编号不会自动带入原卡的脚本。

## 从一个可读的示例开始

先试 [调查优势](../../examples/hooks-v4/) 或 [免于击败](../../examples/hooks-v5/)，两个都是单卡示例。要写调查员可按以下步骤操作。

1. 复制 [hooks-v3 示例文件夹](../../examples/hooks-v3/)，保留 manifest.json 和 text.json。游戏中按[安装与测试说明](../testing.md)启用测试包。修改包 ID 时同步更新 `:tinv:` 卡号、专属限制和文字引用，不要与原例一起使用相同标识。
2. 选择示例调查员，按卡背组牌，加入两张 01037。在「额外」页选中这两张，保存并重开。原有 30 张组牌要求不变。
3. 调查阶段检查直觉牌库是否揭示顶牌，示例设置减费 1。双人同地点时，检查玩家卡的独处判定，场上 01164 的战斗行动，以及另一人抽到 01163 时的代检定选择。用例及边界见[四项接口说明](MOD-RULES-V3.md)。
4. 普通 JSON 卡无需编译。想用 C 计算动态效果时按[混合卡说明](MOD-JSON-WASM.md)编译示例。规则变化会改变包指纹，联机双方使用同版本包，先用新局测试。

## 接口索引

| 我要做什么 | 入口 |
| --- | --- |
| 写 JSON 步骤、条件、匹配器、调查员和剧本 | [JSON 卡语言基础](../json-cards.md)和[消息、修正构造器速查](MOD-CONSTRUCTORS.md) |
| 支援翻面、放宽单卡张数 | [flipAsset 和 unlimitedCopies](MOD-FLIP-COPIES.md) |
| 四种免疫、按印刷卡文匹配、使魔、载具、声明 | [调查员扩展](MOD-INVESTIGATOR-EXTENSIONS.md) |
| 同卡调用 Wasm 和定位错误 | [AHJ1 与编译方法](MOD-JSON-WASM.md) |
| 卡背筛牌、伤害与恐惧、减费、换槽 | [BuildQL 与 hooks-v1](MOD-RULES-V1.md) |
| 跨区特性、隐私、免除横置或弃置自身 | [hooks-v2](MOD-RULES-V2.md) |
| 独处、诡计战斗、额外牌库、代检定 | [hooks-v3](MOD-RULES-V3.md) |
| 优势、劣势、专注、经验等级、牌库时机及不计入张数 | [hooks-v4](MOD-RULES-V4.md) |
| 免于击败、改变生成地点、幕间、跨局效果、单独牌组和平行调查员 | [hooks-v5](MOD-RULES-V5.md) |
| 新增通用能力或提交兼容性测试 | [社区贡献规范](COMMUNITY-CONTRIBUTING.md) |

## 离线检查

在仓库根目录使用 Python 3.9 或更新版本和 jsonschema 4.10 或更新版本。工具不启动游戏，也不会执行 Mod 脚本。

```sh
python3 -m pip install "jsonschema>=4.10"
python3 tools/check-dev.py examples/hooks-v3/manifest.json
python3 tools/check-dev.py examples/hooks-v3/manifest.json examples/hooks-v4/manifest.json examples/hooks-v5/manifest.json examples/hooks-v41/manifest.json examples/hooks-v43/manifest.json examples/hooks-v44/manifest.json --core-json devkit/runtime/core.json
```

第一条检查命令应显示 PASS。第二条联查示例及工具附带的功能清单。验证旧核心时换成其描述文件。校验范围包括[清单结构](../../schemas/manifest.schema.json)、同包 JS 和 Wasm 文件是否存在且非空、卡号重复和部分新字段。源码仓不带编译后的 Wasm，请先按 SDK 说明编译。工具不执行 BuildQL，不判断所有匹配器和 JSON 消息的合法性。最终以配套客户端的安装预览、组牌校验和实际对局为准。

同时启用多个包前，可把各自的清单传给同一条命令。例如检查独立包和合集是否收录了相同卡号：

```sh
python3 tools/check-dev.py examples/hooks-v3/manifest.json examples/investigator-pack/manifest.json
```

工具逐包检查，随后比对通过单包检查的清单。包 ID 或卡号重复时返回非零退出码，并列出两个文件和字段路径。只比较命令行列出的清单，不读取游戏卡表、已安装目录或启用状态。可同时指定 `--core-json`。

扩展能力使用 `requiresFeatures` 声明。只依赖分库的调查员可仅声明 `hooks-v3`，用到 `_hooks` 时还依赖 `hooks-v1`。直接使用底层修正和动态 Wasm 输出时要主动声明相应依赖，离线工具无法从任意程序推断它们。
