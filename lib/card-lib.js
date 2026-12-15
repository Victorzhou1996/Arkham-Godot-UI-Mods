// mod 卡公用函数库（docs/CARD-SCRIPT-HOOKS.md §11.3）。参考 ygocore 的 utility.lua：常见写法写一次，卡脚本只写这张卡特别的部分。
//
// 怎么用：manifest.json 里写 "lib": true，卡脚本里就能用 lib.*（每次调用都在前导常量 EV / FACT / OP / SLOT / SKILL 之后、卡脚本之前跑）。
// 这个文件的内容算进用它的包的哈希（mod 集合 id）：改了它，那些包的旧存档会对不上，联机两边也能比出来。
// 规矩同卡脚本：纯函数，只用整数。只往后加；已有函数的行为不改（要改就起个新名字），免得写好的卡跟着变。
//
// 例（咏春棍，yongchun-test/pride-901.js）：
//   var run = lib.card({
//     enterPlay: () => [lib.addSlot(SLOT.ARCANE, 2)],
//     abilities: [lib.fight({ modifiers: f => [...], passed: f => [...] })],
//   });

const lib = (() => {
  // ── 指令：[op, a, b] ──
  const addSlot = (slot, count) => [OP.ADD_SLOT, slot, count];             // 多 count 个 slot 槽（本卡离场时引擎自动收回）
  const skill = (which, amount) => [OP.SKILL_MOD, which, amount];          // 本次检定 which 技能 +amount
  const damage = amount => [OP.DAMAGE_MOD, amount, 0];                     // 本次攻击 +amount 伤害
  const mayPlaceTopAsProxy = proxy => [OP.MAY_PLACE_TOP_AS_PROXY, proxy, 0]; // 可以把牌库顶的牌面朝下放成同包代理卡（编号 proxy）

  // 去掉 false / null / undefined，卡脚本可以写「条件 && 指令」
  const commands = list => (list || []).filter(c => Array.isArray(c));

  // ── 能力 ──
  // 「➤：攻击」。modifiers(f)：本卡这个能力发起的攻击里问加值；passed(f)：这次攻击检定成功时
  const fight = handlers => Object.freeze({ kind: "fight", modifiers: handlers.modifiers, passed: handlers.passed });

  // ── 用一张描述拼出 run(event, facts) ──
  //   enterPlay(f)：入场时的指令（加槽之类）
  //   abilities：[lib.fight(...), …]，按顺序是能力 1、2…（核心给的 FACT.ABILITY 就是这个序号）
  function card(spec) {
    const abilities = spec.abilities || [];
    const ability = f => abilities[f[FACT.ABILITY] - 1];   // 序号 0 = 不是本卡的能力
    return function run(event, f) {
      switch (event) {
        case EV.ENTER_PLAY:
          return spec.enterPlay ? commands(spec.enterPlay(f)) : [];
        case EV.ABILITIES:
          return abilities.map((a, i) => a.kind === "fight" ? [OP.FIGHT_ABILITY, i + 1, 0] : null).filter(c => c);
        case EV.MODIFIERS: {
          const a = ability(f);
          return a && a.modifiers ? commands(a.modifiers(f)) : [];
        }
        case EV.USE_ABILITY: {
          const a = ability(f);
          return a && a.kind === "fight" ? [[OP.BEGIN_FIGHT, f[FACT.ABILITY], 0]] : [];
        }
        case EV.PASSED: {
          const a = ability(f);
          return a && a.passed ? commands(a.passed(f)) : [];
        }
        default:
          return [];
      }
    };
  }

  return Object.freeze({ card, fight, commands, addSlot, skill, damage, mayPlaceTopAsProxy });
})();
