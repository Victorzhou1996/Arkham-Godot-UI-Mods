# 用 C 写卡（wasm，接口 2）

**先用 JSON**（[json-cards.md](json-cards.md)）。C 只在 JSON 说不出来的时候兜底：比如要按局面算一个很绕的数、要记本卡自己的计数。
例子：[`mods/cards/yc5-dragon-pole-lv5/`](../mods/cards/yc5-dragon-pole-lv5/)（咏春棍 5 级）。

## 1. 包的样子

```
yc5/
  manifest.json      "api": 2, "wasm": "yc5.wasm"
  yc5.wasm           编好的规则（发包时带它；.c 是源码，带不带都行）
  art/…
```

```json
{
  "id": "yc5", "version": "6", "api": 2, "wasm": "yc5.wasm",
  "cards": [
    { "code": ":yc5:001", "kind": "asset", "name": "Dragon Pole", "cost": 3, "level": 5,
      "classes": ["guardian", "mystic"], "skills": ["willpower", "willpower", "combat", "combat"],
      "traits": ["Item", "Weapon", "Melee"], "slots": ["hand", "hand", "arcane"],
      "catalog": { … }, "front": { … }, "art": "art/001.webp" },
    { "code": ":yc5:002", "kind": "proxy", "name": "Aura", "slots": ["arcane"], "front": { … }, "art": "art/002.webp" }
  ]
}
```

卡面字段（`kind` 只能是 `asset` / `proxy`，`classes` `skills` `slots` 的写法）和接口 1 一样，见 [manifest.md](manifest.md) §2。
一个包只有一个 `.wasm`，包里所有卡的规则都在里面，按卡号的编号分（`:yc5:001` 是 1 号）。

## 2. 头文件和公用库

- [`sdk/arkham_mod.h`](../sdk/arkham_mod.h)：写卡用的头文件。`#include` 它，就有下面的事件、常量和 `ah_` 函数。
- `ahstd.wasm`：公用库，把卡说的「稳定指令」翻成引擎能执行的东西。**游戏自带**，跟着游戏更新，mod 不用带、不用重编。源码在 [`sdk/ahstd.c`](../sdk/ahstd.c)，只供参考。

## 3. 一张卡就是一个函数

下面是简化过的写法（完整的见 `yc5.c`）：

```c
#include "arkham_mod.h"

static void dragon_pole(void) {
  switch (ah_event) {
  case AH_ENTER_PLAY: ah_add_slot(AH_ARCANE, 3); break;           /* 你拥有 3 个额外的法术槽位 */
  case AH_ABILITIES:  ah_fight_ability(1, 1); break;              /* [action]：攻击 */
  case AH_MODIFIERS:
    if (ah_ability == 1) ah_skill_bonus(AH_YOU, AH_COMBAT, ah_q_filled_slots(AH_ARCANE));
    break;
  case AH_USE_ABILITY: if (ah_ability == 1) ah_begin_fight(1); break;
  }
}

AH_CARDS({ 1, dragon_pole })       /* 卡号 :<包名>:001 */
```

### 事件（`ah_event`）

| 事件 | 什么时候 | 能说什么 |
|---|---|---|
| `AH_ENTER_PLAY` | 入场 | `ah_add_slot` |
| `AH_ABILITIES` | 列能力（这里不能查局面） | `ah_fight_ability` `ah_action_ability` `ah_fast_in_test` `ah_reaction`，以及它们的费用、次数限制 |
| `AH_MODIFIERS` | 算修正；`ah_ability` = 正在进行的检定来自本卡哪条能力（0 = 不是） | `ah_skill_bonus` `ah_damage_bonus` |
| `AH_USE_ABILITY` | 用能力 `ah_ability` | `ah_begin_fight` 等 |
| `AH_PASSED` / `AH_FAILED` | 本卡能力发起的检定成功 / 失败 | `ah_may_place_top_facedown` 等 |
| `AH_RESUME` | 多步效果续接，`ah_step` 是步骤号、`ah_choice` 是玩家选的 | |

### 能用的函数

| 类 | 函数 |
|---|---|
| 能力 | `ah_fight_ability(n, 行动数)` `ah_action_ability(n, 行动数)` `ah_fast_in_test(n, 技能)` `ah_reaction(n, 时机, 参数)` |
| 费用 / 限制 | `ah_cost_resources(n, k)` `ah_cost_exhaust(n)` `ah_cost_discard_sibling(n, 同包第几张)` `ah_limit_per_test(n, k)` `ah_limit_per_round(n, k)` |
| 修正 | `ah_skill_bonus(给谁, 技能, k)` `ah_damage_bonus(给谁, k)`；给谁：`AH_YOU`（控制者）/ `AH_SELF`（本卡） |
| 效果 | `ah_add_slot(槽位, k)` `ah_begin_fight(n)` `ah_may_place_top_facedown(代理卡是同包第几张)` |
| 查局面 | `ah_q_filled_slots(槽位)` `ah_q_deck_size()` `ah_q_resources()` |
| 本卡计数 | `ah_state(键)` 读、`ah_set_state(键, 值)` 写；存档、撤回、联机自动带上 |

反应时机目前有 `AH_W_AFTER_REVEAL_IN_ABILITY_TEST`（本卡能力发起的检定里，揭示混沌标记后）。
**没有列出来的效果这一版做不到**，不要自己编指令编号。

## 4. 规矩

- **不用浮点，不存状态。** 每次调用内存都复位；要记的数用 `ah_state` / `ah_set_state`。
- **查询要调两次。** `ah_q_` 第一次调用拿到 0，引擎算好以后会再调一次，这时拿到真值。所以函数要能被重复调用、结果只取决于输入。
- 不认识的事件什么都不说。
- 只用头文件里的东西；不链接 libc（`-nostdlib`）。

## 5. 编译

用 clang：

```
clang --target=wasm32 -O2 -nostdlib -fno-builtin -Wall -Wl,--no-entry -Wl,--export=__heap_base \
      -Wl,-z,stack-size=16384 -Wl,--initial-memory=196608 -Wl,--max-memory=196608 \
      -I sdk mods/cards/<包>/<包>.c -o mods/cards/<包>/<包>.wasm
```

[`sdk/build.sh`](../sdk/build.sh) 是游戏仓库里用的原脚本，路径按那边的目录写，照着改一下就行。

## 6. 测试

没有不开游戏的自查工具；装进游戏实际打。见 [testing.md](testing.md)。
