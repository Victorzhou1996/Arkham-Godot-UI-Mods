# 脚本接口（api 1，JavaScript）

## 1. 模型：事实进，指令出

```
规则核心（到了某个时机）
  → 问你的脚本：run(事件号, 事实[8])
  ← 脚本回答：[[op, a, b], …]（几条指令）
  → 规则核心执行这些指令
```

- 脚本**读不到**游戏状态。它只知道核心给的事件号和 8 个整数（事实）。
- 脚本**只能**回答下面 §4 表里的指令。执行指令的是规则核心，所以联机、撤回、存档、回放都照常。
- 每张有规则的卡一个 `.js` 文件，在 manifest 里用 `script` 指过去。文件里定义一个名叫 `run` 的函数（`function run`、`var run =`、`const run =` 都行）。

## 2. 前导常量

每次调用前，游戏先跑下面这段（你的脚本里直接用这些名字，不要自己再定义）：

```js
"use strict";
const EV = Object.freeze({ ENTER_PLAY: 1, ABILITIES: 2, MODIFIERS: 3, USE_ABILITY: 4, PASSED: 5 });
const FACT = Object.freeze({ ABILITY: 0, ARCANE_FILLED: 1, DECK_SIZE: 2 });
const OP = Object.freeze({ ADD_SLOT: 1, FIGHT_ABILITY: 2, SKILL_MOD: 3, DAMAGE_MOD: 4, BEGIN_FIGHT: 5, MAY_PLACE_TOP_AS_PROXY: 6 });
const SLOT = Object.freeze({ HAND: 1, ARCANE: 2, ACCESSORY: 3, BODY: 4, ALLY: 5, TAROT: 6 });
const SKILL = Object.freeze({ WILLPOWER: 1, INTELLECT: 2, COMBAT: 3, AGILITY: 4 });
Math.random = function () { throw new Error("Math.random is not allowed in mod cards: every machine must get the same result"); };
Date = undefined;
```

顺序：前导常量 → 公用函数库（manifest 写了 `"lib": true` 时）→ 你的脚本 → 调 `run(event, facts)`。

## 3. 事件和事实

`facts` 是 8 个整数的数组，用 `facts[FACT.xxx]` 读。没列出的事实一律是 0。

| 事件 | 什么时候 | 给的事实 | 这时有效的指令 |
|---|---|---|---|
| `EV.ENTER_PLAY` (1) | 这张卡即将入场 | 无（全 0） | `ADD_SLOT` |
| `EV.ABILITIES` (2) | 核心列出这张卡有哪些能力（随时可能问） | 无（全 0） | `FIGHT_ABILITY` |
| `EV.MODIFIERS` (3) | 一次检定进行中，这次检定是**本卡的某个能力**发起的，核心来问加值（会被问很多次） | `ABILITY` = 能力序号；`ARCANE_FILLED` = 控制者已被占用的法术槽位数 | `SKILL_MOD`、`DAMAGE_MOD` |
| `EV.USE_ABILITY` (4) | 玩家用了本卡的能力 | `ABILITY` = 能力序号 | `BEGIN_FIGHT` |
| `EV.PASSED` (5) | 本卡能力发起的检定成功 | `ABILITY` = 能力序号；`DECK_SIZE` = 控制者牌库张数 | `MAY_PLACE_TOP_AS_PROXY` |

- 能力序号从 1 开始；`ABILITY` 为 0 表示「不是本卡的能力」。
- 在某个事件里回答了不属于这一行的指令：忽略，不报错。
- **不认识的事件号一律返回 `[]`**（以后会加新事件，老卡要能照常工作）。

## 4. 指令

一条指令是 `[op, a, b]`，三个整数；不用的参数写 0（或省略）。

| 指令 | a | b | 效果 |
|---|---|---|---|
| `OP.ADD_SLOT` (1) | 槽位 `SLOT.xxx` | 个数 | 控制者多出这么多个槽位。本卡离场时自动收回 |
| `OP.FIGHT_ABILITY` (2) | 能力序号 | 0 | 本卡有一个「[action]：攻击」能力（花 1 个行动，用战斗检定，只有控制者能用） |
| `OP.SKILL_MOD` (3) | 技能 `SKILL.xxx` | 加值 | 本次检定中，控制者这项技能 +b |
| `OP.DAMAGE_MOD` (4) | 额外伤害 | 0 | 本次攻击 +a 伤害 |
| `OP.BEGIN_FIGHT` (5) | 能力序号 | 0 | 选择一个敌人，用这个能力发起攻击 |
| `OP.MAY_PLACE_TOP_AS_PROXY` (6) | 同包代理卡的编号（如 `2` 指 `:前缀:002`） | 0 | 给控制者一个「可以 / 不」：把牌库顶 1 张面朝下放进自己的游戏区，由那张代理卡承载（见 §7）。牌库空时不出选项 |

这里没有的编号**不要用**：别的数字在这一版不是公开接口，结果没有保证。

### 一个攻击能力的完整写法（不用 lib）

```js
function run(event, facts) {
  switch (event) {
    case EV.ABILITIES:
      return [[OP.FIGHT_ABILITY, 1, 0]];                    // 能力 1 是「[action]：攻击」
    case EV.USE_ABILITY:
      return facts[FACT.ABILITY] === 1 ? [[OP.BEGIN_FIGHT, 1, 0]] : [];   // 用了能力 1 → 选敌人攻击
    case EV.MODIFIERS: {
      if (facts[FACT.ABILITY] !== 1) return [];             // 不是本卡能力 1 发起的检定
      const out = [[OP.SKILL_MOD, SKILL.COMBAT, 1]];
      if (facts[FACT.ARCANE_FILLED] >= 1) out.push([OP.DAMAGE_MOD, 1, 0]);
      return out;
    }
    default:
      return [];
  }
}
```

只声明 `FIGHT_ABILITY` 而在 `USE_ABILITY` 时不回 `BEGIN_FIGHT`，能力用了也不会发起攻击。

## 5. 必须守的规矩（确定性）

联机两边、撤回前后、读档前后，同样的输入必须得到同样的指令。游戏会按（卡号, 事件, 事实）缓存结果，同样的输入可能根本不再问第二次。

- **纯函数**：结果只取决于 `event` 和 `facts`。
- **只用整数**：返回的每个数必须是整数（不能是 `1.5`、`NaN`、字符串）。计算也只用整数。
- **不用** `Math.random`（会抛错）、`Date`（不存在），不读任何外部东西。
- **不靠全局变量记东西**：每次调用都是全新的环境，上一次写的全局变量这一次读不到。
- 严格模式（`"use strict"`）。没有 `require`、`import`、文件、网络、宿主对象。
- 资源上限（每次调用）：最多 10 万条语句、递归深度 64、内存约 16 MB。超出 = 出错。

返回值：
- 数组，每项是 1～3 个整数的数组；
- 返回 `null` / `undefined` 等于 `[]`；
- 数组里混进 `false`、`null` 之类会出错（用 `lib` 时它会帮你去掉，见 §6）。

### 出错时

脚本抛错、语法错、超出上限、返回值格式不对：**这一步不执行任何指令**，游戏照常往下走；日志里记一行
`MOD ERROR <卡号> event=<事件> facts=[…] <包名>/<文件>: <原因>`（脚本抛的错带 `line <行号>`）。
联机两边跑同一份脚本，出错的结果也一样，不会不同步。脚本有语法错时，整个包装不上（设置 → Mod 里显示出错原因）。

## 6. 公用函数库 `lib`（`"lib": true`）

游戏自带一份 [lib/card-lib.js](../lib/card-lib.js)（本仓库里是同一份的副本，给你看和自查用）。
**游戏只用它自带的那份**，你的包里放一份也不会被用到。库的内容算进你的包的哈希：游戏更新了库，用库的包的旧存档可能对不上。

| 函数 | 返回 |
|---|---|
| `lib.card({ enterPlay, abilities })` | 拼出整个 `run(event, facts)`：按事件分派，按 `FACT.ABILITY` 找到对应能力，去掉 `false` / `null`，不认识的事件返回 `[]` |
| `lib.fight({ modifiers, passed })` | 一个「[action]：攻击」能力。`modifiers(f)`：这个能力发起的攻击里问加值；`passed(f)`：这次攻击成功时 |
| `lib.addSlot(slot, n)` | `[OP.ADD_SLOT, slot, n]` |
| `lib.skill(which, n)` | `[OP.SKILL_MOD, which, n]` |
| `lib.damage(n)` | `[OP.DAMAGE_MOD, n, 0]` |
| `lib.mayPlaceTopAsProxy(n)` | `[OP.MAY_PLACE_TOP_AS_PROXY, n, 0]` |
| `lib.commands(list)` | 去掉不是数组的项 |

`enterPlay(f)`、`modifiers(f)`、`passed(f)` 都返回指令数组，可以写「条件 && 指令」：

```js
var run = lib.card({
  enterPlay: () => [lib.addSlot(SLOT.ARCANE, 1)],          // 你拥有1个额外的法术槽位
  abilities: [                                             // 按顺序是能力 1、2…
    lib.fight({
      modifiers: f => [lib.skill(SKILL.COMBAT, 1), f[FACT.ARCANE_FILLED] >= 2 && lib.damage(1)],
      passed: f => [f[FACT.DECK_SIZE] > 0 && lib.mayPlaceTopAsProxy(2)],
    }),
  ],
});
```

## 7. 代理卡（`"kind": "proxy"`）

代理卡代表「面朝下放进游戏区的一张牌」：

- 由 `MAY_PLACE_TOP_AS_PROXY` 放出来：控制者牌库顶的真牌面朝下压在代理卡下面；
- 代理卡占它自己 `slots` 写的槽位（例如 `["arcane"]`）；
- 代理卡离场（被弃、被移出游戏、因为槽位不够被顶掉……）时，压着的真牌回到拥有者手里，代理卡本身直接消失；
- 代理卡和发出指令的卡必须在同一个前缀下：`:myfirst:001` 的指令写 `2`，指的是 `:myfirst:002`；
- 代理卡不要写 `catalog`（不能放进牌组），`front` 里写 `encounter_code`；一般也不写 `script`、`cost`。

已知限制：「可以 / 不」那个选项的文字目前是游戏里固定的一句，不会随你的代理卡名字变化。

## 8. api 2（wasm，预览）

接口版本 2 让卡的规则写成 WebAssembly 模块（`.wasm`，作者一般用 C 编），由规则核心直接运行，再由游戏自带的函数库 `ahstd.wasm` 把它翻成引擎能执行的东西。能做的事比 api 1 多（反应能力、费用、抽牌等），但：

- manifest 写 `"api": 2` 和 `"wasm": "<包内的 .wasm 文件>"`；函数库 `ahstd.wasm` 由游戏提供，不要放进包里；
- 写卡用的头文件和函数清单**还没有公开**，接口也还可能变；
- 游戏和规则核心都支持 2 才能装（不支持时安装会提示「这个 mod 要更新的游戏」）。

这一版请用 api 1。api 2 的说明等接口定稿后再补进本仓库。
