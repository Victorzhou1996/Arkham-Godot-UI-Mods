# 按密谋读取毁灭

开发版 Mod API 2。在清单顶层的 `requiresFeatures` 数组中加入 `"hooks-v28"`。这三项 `get` 与 [#4](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/issues/4) 中的推进判定共用计数规则。读取不会推进密谋、检查阈值、创建实体或打开响应窗口。

| `kind: "agenda"` 的 `get` | `view.game.agendas[id].doomSummary` 字段 | 读数 |
| --- | --- | --- |
| `effectiveDoom` | `effective` | 这张密谋实际用于比较阈值的总数，反向计数时可为负 |
| `nonAgendaDoom` | `nonAgenda` | 排除所有密谋后，其他来源的有符号贡献。在全场总量应用零下限前计算 |
| `positiveDoom` | `positive` | 其他来源中经忽略效果处理后仍正向计入的量。减项不抵消这个读数 |

如果只关心密谋本身放了几枚毁灭，请用 `token:Doom`。全场的 `view.game.totalDoom` 无法区分以下情形。假设密谋本身有 1 枚毁灭，普通支援上有 1 枚，场上没有其他毁灭。

| 密谋 | `effective` | `nonAgenda` | `positive` |
| --- | ---: | ---: | ---: |
| 01105、86034 | 2 | 1 | 1 |
| 86002、86005、86008 只数自身 | 1 | 0 | 0 |
| 03201 第一夜，确信高于疑惑，具有 `OtherDoomSubtracts` | 0 | −1 | 0 |

再看一张自身没有毁灭的 01105。支援 A 上有 2 枚并忽略 1 枚，支援 B 上有 2 枚且带 `DoomSubtracts`。此时三项依次是 `0, -1, 1`。用总量减去密谋自身标记会漏掉这 1 枚有效正贡献。

## 忽略目标上的毁灭

本版开发核心已包含针对 [#5](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/issues/5) 的修复。沿用已有的 `IgnoreDoomOnThis`，无需改包。旧版核心即使显示了修正，也可能在统计敌人、地点、诡计和场上事件时计入全部毁灭。单独声明 `hooks-v28` 不能判断是否已经修复。

以下写法让在场支援为每个敌人分别忽略最多 2 个毁灭。把这一项放入支援的 `meta._modifiers` 数组。

```json
{"kind":"enemy","matcher":{"tag":"AnyEnemy"},"modifiers":[{"tag":"IgnoreDoomOnThis","contents":2}]}
```

- 有 3 个毁灭时计入 1 个，实体仍有 3 个。移走修正来源后，余下的 3 个重新全部计入。
- 同一目标上的多个忽略量累加，负数按 0 处理，最多忽略这个目标实际持有的数量。不能拿未用完的额度抵扣其他目标。
- 支援、敌人、地点、诡计和场上事件先各自减免，再按 `DoomSubtracts` 或密谋的反向计算规则确定贡献方向。JSON 场景卡本身计入毁灭时也先减免。调查员仍遵循密谋来源限制。
- 全场计数、单张密谋摘要和实际推进均使用这些减免。密谋的阈值修正另算。例如，04146 让 01105 的阈值变为 2，诡计上的 3 个毁灭忽略 2 个后只计 1 个，密谋本身再增加 1 个才会推进。

## 在能力步骤中读取

把下列步骤放在 `steps` 中。此例假定场上只有一张密谋。把查询到的实例 ID 原样传给 `of`。当查询为空、ID 无效、密谋已离场或没有阈值时，三项均为 `null`。分支中先判空，保留数字 0 的含义。

```json
[
  {"query":{"kind":"agenda","matcher":{"tag":"AnyAgenda"}},"mode":"first","bind":"aid"},
  {"let":"effective","be":{"kind":"agenda","get":"effectiveDoom","of":"$aid"}},
  {"let":"nonAgenda","be":{"kind":"agenda","get":"nonAgendaDoom","of":"$aid"}},
  {"let":"positive","be":{"kind":"agenda","get":"positiveDoom","of":"$aid"}}
]
```

多张密谋并存时，按卡效选定一张或逐个读取。被动修正器可用 `each` 查询所有密谋，以 `eachBind: "aid"` 绑定每个 ID，在 `eachLet` 里逐条计算。不要把每张密谋的贡献相加，同一来源可能已分别计入。

## 在支援上显示最多 2 枚可抵扣毁灭

把下列对象加入支援的 `meta._modifiers` 数组。示例只在恰有一张可读密谋时显示。单独使用 [#3 显示计数](https://github.com/Victorzhou1996/Arkham-Godot-UI-Mods/issues/3) 无需声明新特性。此例读取了 `positiveDoom`，所以需要 `hooks-v28`。

```json
{
  "kind":"asset",
  "matcher":{"tag":"AssetWithId","contents":"$id"},
  "let":[
    {"name":"agendas","be":{"query":{"kind":"agenda","matcher":{"tag":"AnyAgenda"}}}},
    {"name":"aid","be":{"first":"$agendas"}},
    {"name":"positive","be":{"get":"positiveDoom","kind":"agenda","of":"$aid"}},
    {"name":"shown","be":{"min":[2,"$positive"]}}
  ],
  "if":[{"eq":[{"count":"$agendas"},1]},{"ne":["$positive",null]}],
  "modifiers":[
    {"tag":"MetaModifier","contents":{"displayCounter":{
      "key":"aid.discount","label":"抵扣","value":"$shown","icon":"doom","hideZero":true
    }}}
  ]
}
```

`displayCounter` 仅提供显示值。它不改变毁灭结算，也不写入 `tokens`。同一支援上的计数请使用不同的稳定 `key`，其余字段见[支援卡的只读动态计数](MOD-DISPLAY-COUNTER.md)。可在 `view.game.assets[id].modifiers` 中查看各项的 `type.contents.displayCounter`。当值为 0 时，客户端按 `hideZero` 隐藏它，原始数据仍可含 0。

**避免循环依赖。** 被动修正器只能看到本轮求值时已有的修正。不要用读数反向生成改变同一读数的修正，例如根据 `positiveDoom` 动态生成 `IgnoreDoomOnThis`。需要按结算时的数值执行规则时，在能力步骤中再读一次。
