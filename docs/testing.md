# 测试

## 1. 先不开游戏

**所有写法**：先用 [schemas/manifest.schema.json](../schemas/manifest.schema.json) 校验 manifest（VS Code 等编辑器在文件开头写 `"$schema"` 就会自动校验）。

**JSON 卡、wasm 卡**没有不开游戏的自查工具，直接装进游戏测（§2）。**JavaScript 卡**可以用自查脚本：

装 Node.js（18 以上），在本仓库根目录：

```
node tools/selftest.mjs <包文件夹> <卡号> <事件号> [事实0,事实1,...]
```

例（示例包，能力 1 发起的攻击、1 个法术槽位被占用时问加值）：

```
node tools/selftest.mjs examples/minimal-pack :myfirst:001 3 1,1
[[3,3,1],[4,1,0]]
```

建议每张卡把每个事件、几组典型事实（0、边界值、很大的值）都问一遍，对照卡文看指令对不对；也问一个不存在的事件号（比如 `9`），应该得到 `[]`。
这只是近似环境（Node，不是游戏里的脚本引擎），最终以游戏为准。

## 2. 装进游戏

1. 打 zip：压整个包文件夹，或者只压里面的文件。
2. 设置 → Mod → **从 zip 安装…** → 选 zip。游戏先检查，能装会显示包名、版本、卡数，确认后安装。
3. 点 **立即重启**（装上、卸载、开关都要重启才生效）。手机上是退出游戏再打开；各平台怎么选 zip 见 [README](../README.md#各平台怎么装100-起六个平台都能装)。
4. 回到设置 → Mod，看你的包是不是「已装上」；出错会显示原因。
5. 组牌工坊搜你的卡 → 放进牌组 → 开一局，把卡文写的每种情况都实际打一遍。mod 剧本在选剧本的地方能找到。

**JSON 卡特别要注意**：写错的步骤不报错，只是这一步什么都不做。所以每个分支（成功、失败、没有目标、到上限、选了每个选项）都要在游戏里实际打到一次，看结果对不对。

改了文件要重新打 zip、再装一次（同名的包会被替换），然后重启。
「打开 mod 文件夹」可以看到装好的包；也可以直接改那里的文件再重启，但记得最后把改动同步回你的源文件夹。

## 3. 跟踪日志

想看核心每一步问了你的卡什么、脚本回答了什么：

1. 设置 → Mod 页上写着「mod 放在：…」。这个文件夹的**上一级**是游戏的数据目录，里面有（或新建）一个 `mods.json`。
2. 在 `mods.json` 里加 `"trace": true`，例如：
   ```json
   { "trace": true }
   ```
   已经有别的字段（`disabled`、`remove`）就保留，只加这一项。
3. 重启游戏。

游戏日志文件是 `logs/godot.log`（在游戏的用户数据文件夹里；Windows 上通常是 `%APPDATA%\ArkhamUI-New\logs\godot.log`）。
跟踪日志一行一次询问：

```
MOD :myfirst:001 event=3 facts=[1,1,0,0,0,0,0,0] -> [[3,3,1],[4,1,0]] 0.42ms
```

同样的询问只真正跑一次，之后走缓存，所以同一个局面可能只看到一行。测完把 `trace` 关掉（删掉或写 `false`）。

## 4. 日志里的其他行

| 行 | 意思 |
|---|---|
| `MOD loaded my-first-mod 1, …` | 启动时装上了哪些包（`off …` 是关掉的，`trace on` 是跟踪开着） |
| `MOD ERROR <文件夹名>: <原因>` | 这个包没装上（原因见 §5） |
| `MOD ERROR <卡号> event=… facts=[…] <包>/<文件>: <原因>` | 脚本这一步出错，这一步什么都没做 |
| `MOD FX skipped …` / `MOD FX sound skipped …` | `fx` 里有一条写错了，被跳过 |

## 5. 常见问题

**安装时被拒绝**（提示原文）：

| 提示 | 怎么办 |
|---|---|
| 不是 zip 文件，或者文件损坏 | 重新压缩 |
| zip 里找不到 manifest.json | `manifest.json` 要在最外层，或在唯一的一个文件夹里（不能再深） |
| zip 里有不止一个 mod，请一个一个装 | 一个 zip 只放一个包 |
| zip 里的文件太多 / zip 太大 | 最多 5000 个文件，解压后最多 256 MB |
| zip 里有不安全的路径 | 不要有绝对路径或 `..` |
| manifest.json 读不了 | JSON 语法错，或者类型不对（`version` 要写成字符串） |
| 包名“…”不合规 | 小写字母、数字、`-`、`_`，最长 40 个字符 |
| 和游戏自带的 mod 同名 | 换包名 |
| 这个 mod 要更新的游戏（接口版本 N，现在是 M） | `api` 写大了；JavaScript 卡写 `1` |
| 卡号“…”不合规 | 写成 `:前缀:编号` |
| 卡号“…”和已有的卡重复 | 换前缀 |
| 卡牌缺少卡号或名称 | 每张卡都要有 `code` 和 `name` |
| 规则核心不支持卡牌“…”的类型（…） | JSON 卡的 `type` 不在支持的列表里（`investigator` 要游戏 1.0.1）；或非 JSON 卡的 `kind` 不是 `asset` / `proxy` |
| 卡牌“…”的格式不对 | JSON 卡的 `def` / `meta` 不是对象；或 `classes` `skills` `slots` 拼错 |
| 剧本缺少编号 | `scenarios` 里每个剧本都要有 `code` |

**设置 → Mod 里显示「不兼容，已停用：…」**：1.0.0 起，启动时也会逐张检查卡牌，原因同上表；只停用这一个包，别的 mod 照常。

**设置 → Mod 里显示「出错」**（启动时读包失败，原因多是英文）：

| 原因 | 意思 |
|---|---|
| `manifest.json has no id` / `a card has no code` | 缺字段 |
| `… is already a card` | 卡号和已有的卡或别的 mod 重复 |
| `a mod named … is already there` | 包名和别的包重复 |
| `needs mod API N, this game only has M` | 游戏太旧，或 `api` 写错 |
| `needs mod API N, the rules core only has M` | 规则核心不支持这个接口版本 |
| `needs _lib/card-lib.js, which is missing or broken` | 写了 `"lib": true` 但游戏里的函数库不可用 |
| `api 2 needs "wasm" in manifest.json` | 接口 2 的 wasm 包没写 `wasm` 字段 |
| 带文件名和行列号的语法错误 | 脚本有语法错，整个包没装上 |

**显示「已装上」，但牌局里卡不起作用 / 显示不对：**
- 卡面里的 `classes`、`skills`、`slots`、`kind` 拼错，或 `catalog` 缺 `code` / `name` / `type_code`：规则核心会拒绝登记，**这时所有 mod 的卡都不生效**，不只是写错的那个包。对照 [manifest.md](manifest.md) §2.1 检查，或用 [schemas/manifest.schema.json](../schemas/manifest.schema.json) 校验。
- 卡没有中文名、卡文：`front` 没写或 `front.code` 和卡号不一致。
- 组牌工坊搜不到：没写 `catalog`，或 `front` 不全。
- 组牌工坊显示 30/30，开局却说「需要 30 张，现在 29 张」（或多放一张反而能开）：`catalog` 里没写 `"encounter_code": null`，1.0.0 的规则核心没把这张卡算进张数。补上这一行（[manifest.md](manifest.md) §4）。1.0.1 起不写也照常计数。
- 能力按钮没有：`EV.ABILITIES` 没回答 `FIGHT_ABILITY`。用了能力却没发起攻击：`EV.USE_ABILITY` 没回答 `BEGIN_FIGHT`。
- 开跟踪日志看核心问了什么、脚本答了什么。

**存档打不开，提示用到了没装上（或版本不同）的 mod：** 提示里写着缺的是哪个包。要么没装，要么现在装的这一版改过规则（见 [manifest.md](manifest.md) §6）。装回当时那一版才能打开；作者确认规则没改坏的话，发新版时把旧版指纹写进 `compatSha256`。1.0.0 起只改卡图、文字、版本号不会这样。
继续一局缺 mod 的游戏时，游戏会提示怎么恢复，然后回到主菜单。

**想确认是不是 mod 引起的问题：** 设置 → Mod 里把它关掉，重启再试。

## 6. 发布前清单

- [ ] 每张卡的每个事件都用 `tools/selftest.mjs` 问过，不认识的事件返回 `[]`。
- [ ] 在游戏里实际打过：卡文写的每种情况都触发过一次，跟踪日志里的指令和预期一样。
- [ ] 组牌工坊能搜到、能加进牌组；牌组导出再导入，内容一样。
- [ ] 用这张卡存档、读档、撤回都正常。
- [ ] 设置 → Mod 里关掉它再打开，正常。
- [ ] 卡名、卡文中英文都有，`pack_name` 标「（自制）」；卡图（如果有）是你有权使用的。
- [ ] `version` 改过；改了规则的新版本，想让旧存档继续能读就写 `compatSha256`。
- [ ] JSON 卡：每个分支都在游戏里打到过一次。剧本：每个结局都打到过，结局图、冒险参考卡显示正常。
