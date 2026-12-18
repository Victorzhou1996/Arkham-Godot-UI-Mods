# 睡谷传说 · mod 包 `slh`（试做，0.4.2）

把规则核心里的《睡谷传说》（自制剧本，非官方翻译）用核心的 **JSON 自定义卡语言**重写成剧本 mod，用来测 mod 接口能不能写完整剧本：开局局面和逐张卡的结果都和核心里的原版对照过。

| 文件 | 内容 |
|---|---|
| `gen.py` | 生成器：读 `logic.py`、卡面和文字，写出 `manifest.json`、`text.json`。`python -I gen.py` 直接跑（卡面读 `i18n/fronts-src.json`，卡图用 `art/` 里的） |
| `logic.py` | 每张卡的规则（地点、敌人、诡计、场景/密谋、混沌标记、结局） |
| `manifest.json` | 生成好的包清单（卡面 + 规则 JSON） |
| `text.json`、`i18n/` | 中英文文字（中文为非官方翻译；术语对照 0712 卡表）；`i18n/fronts-src.json` 是各卡卡面 |
| `ai.json` | 给游戏内 AI 的提示 |

**状态**：1.0.0 起正式版就能装（规则核心自带 JSON 卡语言）；`manifest.json` 里的 `"dev": true` 只是标明这是试做包，不影响安装。卡图在 `art/`（原作者已开源；中文卡面用开源制卡器重排）；结局图 `art/ending-1.webp`、`ending-2.webp`（manifest 剧本里的 `endings`）；冒险参考卡 `art/001.webp`、`001b.webp`（剧本里的 `reference`，牌桌左上角剧本名悬停或点开看）。

**版本**：0.4.2 加冒险参考卡。0.3、0.4、0.4.1 的规则和 0.4.2 一样，它们的旧指纹写在 `compatSha256` 里，用这几版存的档照样能读。

> English: The Legend of Sleepy Hollow rewritten as a JSON scenario mod (trial). Installs on official builds from 1.0.0. Card art is in `art/` (released as open source by the original author).
