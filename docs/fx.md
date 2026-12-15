# 动效和音效：`fx`

mod 不能带前端代码，但可以从游戏**现成的**几种效果和音效里选，在牌桌上某个时机播放。
写在 manifest 每张卡的 `"fx"` 里。它只给界面用，不影响规则（但算进包的哈希，见 [manifest.md](manifest.md) §6）。

```json
"fx": {
  "enter":   { "effect": "motes",   "color": "violet", "sound": "play-card" },
  "ability": { "effect": "caption", "color": "#7fd0ff", "text": { "zh": "符文共鸣", "en": "Rune hum" } },
  "leave":   { "effect": "pulse",   "color": "ruby",   "sound": "sfx/break.ogg" }
}
```

## 时机（键）

| 键 | 什么时候 |
|---|---|
| `enter` | 这张卡出现在牌桌上（入场） |
| `leave` | 这张卡离开牌桌（在它最后的位置播） |
| `exhaust` | 横置 |
| `ready` | 重置 |
| `ability` | 用了这张卡的能力（以规则核心记下的「已使用能力」为准） |

每个时机最多一条。不认识的时机跳过，日志里记 `MOD FX skipped …`，不影响别的。

## 每条的字段

| 字段 | 默认 | 取值 |
|---|---|---|
| `effect` | `"pulse"` | `pulse` 一圈光 · `ripple` 卡的边框涟漪（找不到卡的位置时改成一圈光）· `motes` 光点上浮 · `caption` 卡下方一行字（要写 `text`）· `none` 不放效果、只放音效 |
| `color` | `"gold"` | `gold` `ruby` `pearl` `jade` `violet`，或 `"#rrggbb"`。认不出的颜色按 `gold` |
| `text` | 无 | `caption` 显示的字。可以写一个字符串，也可以写 `{"zh": …, "en": …}`（按游戏语言选，缺的用另一种）。**最多 12 个字**，多的截掉 |
| `sound` | 无 | 游戏已有的音效名（见下），或包里的音效文件 |

不认识的 `effect` 整条跳过。

## 音效

**游戏已有的音效名**（`sound` 里不带 `/` 和 `.` 就按音效名找）：

`click` `draw` `play-card` `shuffle` `encounter` `chaos` `chaos-place` `chaos-draw` `test-success` `test-fail` `damage` `horror` `doom` `act` `agenda` `phase` `turn`

**包里的音效文件**（带 `/` 或 `.` 就按文件找，路径相对包文件夹）：
- 只认 `.ogg`、`.wav`；
- 必须在包文件夹里面，每个最多 1 MB；
- 不合格的跳过，日志记 `MOD FX sound skipped …`。

音效跟着玩家的音效开关和音量走。

## 什么时候不播

和牌桌上其他动效一样：
- 玩家打开了「减少动态效果」；
- 回放、撤回的时候；
- 这张卡当时在牌桌上没有可见的位置（比如所在区域收起来了）。

效果只是提示，别让玩家必须看到它才知道发生了什么；规则上的事要写在卡文里。
