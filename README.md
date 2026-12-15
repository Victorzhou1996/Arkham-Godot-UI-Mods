# 诡镇奇谈 Mod 制作说明

给「诡镇奇谈」（非官方的《诡镇奇谈卡牌版》客户端）做卡牌 mod 的说明、接口和示例。
本仓库有说明文档、接口描述、公用函数库、示例包，以及已做好的 mod 源码（`mods/`，含卡图）；不含游戏本体。

> English: this repository documents how to write card mods for 诡镇奇谈, an unofficial Arkham Horror LCG client.
> The docs are in Chinese; the schemas, code and examples are language-neutral.

---

## 1. mod 是什么

一个 mod 是一个文件夹（打成 zip 分发），里面有：

| 文件 | 必须 | 内容 |
|---|---|---|
| `manifest.json` | 是 | 包名、版本、接口版本；每张卡的卡面数据（规则核心用的、组牌用的、界面显示用的） |
| `<卡>.js` | 有规则的卡要 | 这张卡的规则：一个函数 `run(event, facts)`，返回几条指令 |
| `ai.json` | 否 | 给游戏内 AI 的提示：这张卡大概怎么用 |
| 图片 | 否 | 卡图（整张卡面），png / jpg / webp |
| 音效 | 否 | `.ogg` / `.wav`，每个不超过 1 MB，给 `fx` 用 |

### 能做的

- **新的玩家卡**：支援卡（`asset`），以及被「面朝下放进游戏区」时用的代理卡（`proxy`）。
  卡面（名字、费用、等级、职阶、技能图标、特性、槽位）写在 manifest 里，组牌工坊能搜到、能放进牌组、能验证。
- **卡的规则**：规则核心在固定的时机（入场、列能力、算加值、用能力、检定成功）来问你的脚本，
  脚本回答几条**固定指令**（加槽位、「[action]：攻击」能力、技能加值、伤害加值、发起攻击、把牌库顶面朝下放成代理卡）。
  执行这些指令的是规则核心，所以联机、撤回、存档、回放都照常。
- **前端动效**：从游戏现成的几种效果和音效里选，在卡入场、离场、横置、重置、用能力时播放（`fx`）。
- **AI 提示**：让游戏内 AI 知道这张卡是武器、找线索的还是别的（`ai.json`）。

### 不能做的

- 不能带任何前端代码（C#、GDScript、场景、着色器），不能改界面。
- 脚本拿不到游戏状态，只拿到核心给的几个整数（「事实」）；也只能回答上面那几种指令。
  指令表里没有的效果（比如抽牌、治疗、反应能力）**这一版做不了**，不要用别的数字硬凑。
- 不能用随机数、时间、文件、网络。
- 这一版**只支持卡牌 mod**：mod 剧本、支线剧本还不支持。
- 只有**电脑版（Windows）**能装 mod；手机版、Mac 版还不行。

---

## 2. 快速上手

1. **复制示例**：把 [`examples/minimal-pack/`](examples/minimal-pack/) 复制一份，改名。
2. **改 manifest.json**：换包名 `id`、卡号（`:你的前缀:001`）、卡面数据。字段见 [docs/manifest.md](docs/manifest.md)。
3. **写规则**：改 `.js`。接口见 [docs/script-api.md](docs/script-api.md)。可以先不开游戏自查：
   ```
   node tools/selftest.mjs <你的包文件夹> <卡号> <事件号> [事实,...]
   ```
4. **打 zip**：压整个文件夹，或者只压里面的文件。`manifest.json` 要在 zip 最外层，或者在 zip 里唯一的一个文件夹里。
5. **装**：游戏里 设置 → Mod → 从 zip 安装… → 确认 → 立即重启。
6. **测**：组牌工坊搜你的卡，放进牌组开一局。出问题时打开跟踪日志看每一步，见 [docs/testing.md](docs/testing.md)。

装上、卸载、开关 mod，都要**重启游戏**才生效。

---

## 已做好的 mod

源码在 [`mods/`](mods/)，按类型分：[`mods/cards/`](mods/cards/)（卡牌）、[`mods/scenarios/`](mods/scenarios/)（剧本）。C 写卡用的头文件和编译脚本在 [`sdk/`](sdk/)。

---

## 3. 文档

| 文件 | 内容 |
|---|---|
| [docs/manifest.md](docs/manifest.md) | `manifest.json` 每个字段：必填、类型、限制 |
| [docs/script-api.md](docs/script-api.md) | 脚本接口：事件、事实、指令、公用函数库 `lib`、确定性规矩、出错时怎样 |
| [docs/fx.md](docs/fx.md) | 动效和音效 `fx` |
| [docs/ai-hints.md](docs/ai-hints.md) | `ai.json` 格式 |
| [docs/testing.md](docs/testing.md) | 怎么装、怎么测、日志怎么看、常见报错 |
| [schemas/manifest.schema.json](schemas/manifest.schema.json) | manifest 的 JSON Schema（编辑器里可以直接校验） |
| [lib/card-lib.js](lib/card-lib.js) | 公用函数库（游戏里自带同一份；这里是给你看、给自查工具用的） |
| [tools/selftest.mjs](tools/selftest.mjs) | 不开游戏问一张卡的脚本 |
| [examples/minimal-pack/](examples/minimal-pack/) | 能直接装的最小示例包 |
| [AGENTS.md](AGENTS.md) | 让 AI 助手（Claude、GPT 等）帮你写 mod 时，先让它读这个 |

---

## 4. 发布前要知道的

- **卡号定了就别改。** 玩家的牌组、存档里记的是卡号。
- **包里的文件一改（`tests/` 文件夹和 `ai.json` 除外），用过这个包的卡的旧存档就打不开了**，
  游戏会提示「这个存档用到了没装上（或版本不同）的 mod」。改动发布前想好，发新版时改 `version`。
- 用了 mod 卡的牌组只能在装了同一个 mod 的诡镇奇谈里打开；ArkhamDB 等网站不认。
- 联机时以主持人为准；对方没装同样的 mod 会收到提示，卡可能显示不全。双方最好装同一个 zip。
- 不要用官方卡图、官方卡文或别人的作品，除非你有授权。卡面上标「自制」。

---

## 5. 让 AI 帮你写

把本仓库给 AI 助手，让它先读 [AGENTS.md](AGENTS.md)。里面写了它必须守的规矩、准确的格式和检查清单。
AI 写完以后，用 `tools/selftest.mjs` 自查，再装进游戏实际打一局。

---

## 许可

本仓库的文档、示例和代码以 [MIT 许可证](LICENSE) 发布。
