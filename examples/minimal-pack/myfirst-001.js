// 符文短棍 Runed Baton（:myfirst:001）
// [action]：攻击。本次攻击得到+1[combat]。如果你至少有1个法术槽位被占用，本次攻击+1伤害。
//
// manifest.json 里写了 "lib": true，所以这里能用 lib.*（见 docs/script-api.md）。
// 规矩：纯函数、只用整数、不用 Math.random / Date、不靠全局变量记东西。

var run = lib.card({
  abilities: [
    // 能力 1：「[action]：攻击」
    lib.fight({
      // 本卡这个能力发起的攻击检定里，核心来问加值
      modifiers: f => [
        lib.skill(SKILL.COMBAT, 1),
        f[FACT.ARCANE_FILLED] >= 1 && lib.damage(1),   // 条件不成立时是 false，lib 会去掉
      ],
    }),
  ],
});
