# Mod 开发工具 devkit-20261228.3

这里提供与本次接口匹配的前端 Mod 加载器、工坊选牌与桌面展示代码片段、Windows x64 规则核心及独立验证程序。可以在本地检查作者包从加载到核心登记的过程。开发工具没有游戏画面、卡图、完整卡表或玩家存档。请勿覆盖正式版安装目录。

[更新说明](../CHANGELOG.md) · [直接伤害和直接恐惧](../docs/dev/MOD-DIRECT-ASSIGNMENT.md) · [安全绳示例](../examples/hooks-v44/) · [共享标记和敌人弃置](../docs/dev/MOD-PRINTED-ABILITY-USES.md) · [共享标记示例](../examples/hooks-v43/) · [组牌职阶复用](../docs/dev/MOD-FACTION-REF.md) · [同地人数事件](../examples/hooks-v41/) · [打出条件](../docs/dev/MOD-PLAY-CRITERIA.md) · [视为已支付](../docs/dev/MOD-TREAT-COSTS-AS-PAID.md)

核心 `b73f0b66` 的 DLL SHA-256 为 `d430d4d26792778aa8b9a399975880280f0adc5de1f949fbfd8628f86bc64f5f`。历史项目可使用 [1.0.4 对应工具](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/tree/devkit-1.0.4)，请勿混用不同版本的校验清单和核心。

## 试跑示例

需要 .NET 8 SDK、Python 3.10 或更新版本。原生验证使用 Windows x64 与 64 位 Python。首次编译从 NuGet 获取 Jint 及 Acornima。请先检查源码，只加载可信的本地示例。下列命令从本仓库根目录运行。

```powershell
Invoke-WebRequest -Uri "https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/releases/download/devkit-20261228.3/arkham_core.dll" -OutFile "devkit/runtime/arkham_core.dll"
python -B devkit/verify.py examples
```

验证器加载指定文件夹中带 manifest.json 的子目录。若要只跑一个示例，可把 examples/hooks-v3 复制到空目录 my-mods 下，再执行 `python -B devkit/verify.py my-mods`。会先显示 PASS frontend、包名和工坊条目数，再显示 PASS native registration 及核心哈希前缀。运行中不需要登录，也不写游戏存档。

只做前端检查时加 `--frontend-only`，可跳过核心下载和原生验证。使用 BuildQL 时用 `--build-cards 文件路径` 指向匹配游戏版本中的 cards-zh-cn.json。使用接口 2 的 Wasm 时把 runtime/ahstd.wasm 复制到自己的 my-mods 目录，与各个包的目录同级。

## 范围

- frontend 中的 C# 文件取自配套客户端，包含加载、规则展开、组牌查询、导出和安装校验逻辑。命令行入口读解压后的目录，不执行安装或联网。用独立的 DeveloperHost 接收登记请求，语言格式化固定为中文。没有载入客户端原始卡表做重号检查，也没有提供卡面文本展开所需的完整数据。
- [工坊选牌](frontend/workshop.ts.txt) 和 [牌桌显示](frontend/table.cs.txt) 保留 1.0.4 的源代码摘录，便于核对候选卡、牌库大小、费用和技能牌提示。它们依赖客户端的状态和控件，不参与命令行构建。
- [核心描述](runtime/core.json) 使用 modApi 2，支持 buildql-v1、hooks-v1 至 hooks-v44。原生核心单独放在[开发工具附件](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/releases/tag/devkit-20261228.3)，487,319,040 字节。校验脚本会核对 SHA256 并调用 registerModPacks。登记通过后，组牌、效果、存读档和多包兼容性仍需在对应开发版客户端复验。
- [说明和示例](../docs/dev/README.md) · [版本记录](../CHANGELOG.md)
