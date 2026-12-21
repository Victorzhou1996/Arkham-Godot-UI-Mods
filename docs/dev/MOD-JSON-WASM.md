# 开发版同一张卡使用 JSON 和 Wasm

调查员组牌条件、伤害、费用、特性、关键词和换槽见 [BuildQL 与规则钩子](MOD-RULES-V1.md)。提交通用扩展前请看[社区贡献与兼容性复核](COMMUNITY-CONTRIBUTING.md)。

适用于支持 AHJ1 的开发核心。dev-20261221.1 和正式版 1.0.2 不支持。旧客户端可能忽略调用。联机前确认所有人使用相同开发版、规则核心和 Mod 文件。

[完整 manifest](../../sdk/hybrid/manifest.json) · [C 示例](../../sdk/hybrid/hybrid.c) · [SDK 头文件](../../sdk/hybrid/arkham_hybrid.h) · [消息与修正构造器速查](MOD-CONSTRUCTORS.md)

## 从一张支援卡开始

示例卡 `:hybrid:001` 有两个效果。发动免费能力时，获得 2 资源。在场时，控制者战斗 +1。两种效果由同一份 Wasm 计算。只登记一次卡号，JSON 负责能力、触发时机和目标。简单效果仍可直接写 `push` 或 `modifiers`。

1. 在包的 manifest.json 中设置 `"id":"hybrid"`、`"api":2`、`"wasm":"hybrid.wasm"`。卡牌使用 `"kind":"json"`，卡号以 `:hybrid:` 开头。更改包名时一并改卡号。模块文件路径相对 manifest.json。本例是开发测试包，须保留 `"dev":true`。
2. 在卡牌 `meta._abilities[0].steps` 中把调用单独写成一步。下例先调用 Wasm，再执行普通 JSON 步骤，合计获得 3 资源。完整示例只含第一步。

```json
[
  {"wasmCall":{"slot":1,"args":{"amount":2}}},
  {"push":{"tag":"TakeResources","contents":["$iid",1,"$source",false]}}
]
```

3. 在同一张卡的 `meta._modifiers` 中增加一项。这里的 `$controller` 是支援的控制者。修正查询可能频繁执行，保持纯计算，不要在这里发消息。

```json
[
  {
    "kind":"investigator",
    "matcher":{"tag":"InvestigatorWithId","contents":"$controller"},
    "modifiers":[],
    "wasmCall":{"slot":2}
  }
]
```

4. 用 SDK 实现 `ah_json_call`。示例用 `AH_PUSH_JSON` 和 `AH_MODIFIER_JSON` 包装数组。使用自己的语言也可以实现下方的二进制协议。将编译出的 hybrid.wasm 和 manifest.json 放在同一目录。开发测试示例不含卡图和组牌目录，复验脚本会把卡直接放入场。

### 调查员怎么写

调查员卡保留 `kind=json` 和 `type=investigator`。把上面的步骤放进自己的能力中，发动者用 `$iid`。在调查员自己的常驻修正里，匹配自身要用 `$id`。此时没有正在发动能力的调查员，写成 `$iid` 可能匹配不到目标。以下写法已在第二个包的调查员上实测。

```json
{"kind":"investigator","matcher":{"tag":"InvestigatorWithId","contents":"$id"},"wasmCall":{"slot":2}}
```

调用位置限于自定义 JSON 卡原有的步骤入口和 `_modifiers` 条目。支援与调查员的能力、修正已实测。其他卡种依赖它们已有的执行时机，例如事件的 `_onPlay`，不会自动获得新的触发窗口。组牌限制、任意卡面字段和剧本顶层不使用这套入口。调用只向核心返回消息或修正，不能直接将返回值赋给 `let`。

## 调用和返回值

| 字段 | 约定 |
| --- | --- |
| `slot` | 必填，0 至 65535 的整数。由作者分配，可以在同包不同卡之间复用。 |
| `args` | 可选对象，默认 `{}`。由当前 JSON 环境替换占位符，可传前一步 `let` 绑定的值。不要传模块名，不能跨包调用。 |
| `pushJson` | 步骤模式唯一允许的返回字段，值为 Message 数组。顺序进入当前结算流程。 |
| `modifierJson` | 修正模式唯一允许的返回字段，值为 ModifierType 数组。先处理同条目的静态 `modifiers`，再追加动态结果。使用 `each` 时每组绑定分别调用。 |

slot 1 的完整返回值如下。普通 JSON 的 `push` 接受单个消息，Wasm 即使返回一个消息也要用数组。

```json
{"pushJson":[{"tag":"TakeResources","contents":["$iid",2,"$source",false]}]}
```

slot 2 的完整返回值如下。注意这个构造器使用与 tag 同级的命名字段。

```json
{"modifierJson":[{"tag":"SkillModifier","skillType":"SkillCombat","value":1}]}
```

返回项可使用当前环境已有的占位符。示例 C 代码只识别 `{"amount":1}`、`{"amount":2}` 和修正的 `{}`，复杂数据请使用 JSON 解析器。需要更多局面信息时，先在 JSON 里查询，再经 args 传入。Wasm 不能直接读取整局状态或改写核心规则。新结算时机、底层强制判定仍可能需要核心支持。

## 自行实现 AHJ1

沿用 API 2 的 `ah_buf()`、`ah_cap()` 和 `ah_main(len)`，三个函数均返回 i32。前两个返回共享缓冲区地址和容量。调用前核心写入下表的数据，调用后模块从同一地址写回 UTF-8 JSON，返回字节数，无尾零、无返回头。写回前先读完输入。

| 偏移 | 内容 |
| --- | --- |
| 0–3 | ASCII 字节 `AHJ1` |
| 4–7 | slot，无符号 32 位小端整数 |
| 8–11 | 模式，无符号 32 位小端整数，1 为步骤，2 为修正 |
| 12 至末尾 | UTF-8 JSON 参数对象，替换占位后按 UTF-8 键排序，嵌套对象同样处理 |

绑定后的参数和原始返回值各不超过 65536 字节，缓冲区需要额外容纳 12 字节输入头。每次最多返回 64 项，允许空数组。不要返回重复键、递归调用、同时包含两个返回字段或嵌套发动能力的消息。整个返回批次解码通过后才应用。出错时丢弃本次动态结果，保留静态修正和独立的 JSON 步骤。

原 API 2 整数指令接口保持原协议。若包中还有老式 Wasm 卡，唯一的模块入口须按头四字节分派，普通整数指令继续走原处理函数。此处提供的最小 C 示例仅处理 AHJ1。无需为纯 JSON 包新增 Wasm 文件。

## 排查错误

安装和启动时优先看卡号和路径，例如 `meta._abilities[0].steps[0].wasmCall.slot`。索引从 0 开始。运行时按 `AHJ1 pack=hybrid card=:hybrid:001 slot=1 mode=1` 搜索诊断，先核对包、卡、slot 和模式。

在开发版中搜索日志 `MOD ERROR card`。步骤错误是 mode=1，修正错误是 mode=2。开发版或标为 dev 的包会显示中文提示。过长的错误会省略中间的候选列表，保留末尾实际收到的 tag。修正匹配器没有命中时不会发动调用，也不会收到 Wasm 返回格式错误。

例如，`slot=91 mode=1` 后的 `pushJson[1] tag=BadMessage` 指向 91 号调用返回的第二条消息。即使第一条合法，本次也不会发出任何消息。`modifierJson[1] tag=BadModifier` 同理，去检查修正数组的第二项。排查时请以自己的 slot 和 tag 为准。

| 现象 | 检查方法 |
| --- | --- |
| 找不到模块 | 检查压缩包内相对路径、大小写、文件是否为空，确认没有引用相邻目录。 |
| 缺少修正 | 检查 kind 和 matcher，确认目标在场、条件成立，wasmCall 跟 modifiers 同级。 |
| `expected only array` | 只返回对应模式的字段，值为数组，不能夹带额外字段。 |
| 消息或修正无法解码 | 按速查表核对 tag、contents、同级字段及当前环境能绑定的变量。检查同批其他项。 |
| `recursive` | 移除嵌套的 wasmCall、pushJson、modifierJson 及再次发动能力的指令。 |
| `64 KiB` 或 `64 results` | 缩小单次数据或减少项数。 |

## 本机复验

在本仓库根目录用 clang、wasm-ld 和 Node.js 运行下列命令。输出目录应为空。只安装 manifest.json 与 hybrid.wasm，带 errors 的模块专供错误测试。

```sh
sh sdk/hybrid/build_hybrid.sh /tmp/arkham-hybrid
node sdk/hybrid/check_hybrid_sdk.mjs /tmp/arkham-hybrid
python3 tools/check-dev.py /tmp/arkham-hybrid/manifest.json
```

预期输出含 AHJ1 SDK PASS。进入配套开发版后，示例支援在场时控制者战斗 +1，发动能力获得 2 资源。SDK 只检查模块协议，实际结算请在开发版验证。
