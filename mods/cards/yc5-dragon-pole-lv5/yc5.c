/* mod 包 yc5：咏春棍（5 级，自制，非官方）:yc5:001 + 光环 :yc5:002（docs/MOD-GENERIC-HOOKS.md §7）
 *
 * 费用 3，手部 x2 + 法术槽位（本卡自己占 1 个法术槽位，攻击时也算一个被占用的槽位）；图标 2 意志 2 战斗（作者 12-14）。
 * 你拥有3个额外的法术槽位。
 * ➤：攻击。你每有一个法术槽位被占用，本次攻击得到+1[战斗]。如果至少有2个法术槽位被占用，本次攻击+1伤害；
 *   如果至少有4个，改为+2伤害。如果你检定成功，你可以将你牌库顶的1张卡牌正面朝下放到你的游戏区域，作为一个光环。
 *   （它占用1个法术槽位。如果它离场，将其加入你的手牌。）
 * [反应] 在你用咏春棍攻击、揭示混沌标记后，横置咏春棍并弃置你控制的1个光环：本次攻击得到+2[战斗]。（作者 12-14：改为横置，原「每次检定限一次」去掉）
 */
#include "arkham_mod.h"

#define FIGHT 1
#define BOOST 2
#define AURA 2         /* 光环 :yc5:002 */
#define KEY_BOOSTED 1  /* 本卡计数：这次攻击用过反应 */
#define KEY_ATTACKING 2 /* 本卡计数：正在用本卡攻击（结果出来前）。引擎「揭示混沌标记后」的时机要到检定整个结束才关，
                          检定成功后放下的光环会让反应又能用；所以只在结果出来前列出反应能力 */

static void yongchun5(void) {
  switch (ah_event) {
  case AH_ENTER_PLAY:
    ah_add_slot(AH_ARCANE, 3);
    break;
  case AH_ABILITIES:
    ah_fight_ability(FIGHT, 1);
    if (ah_state(KEY_ATTACKING)) {
      ah_reaction(BOOST, AH_W_AFTER_REVEAL_IN_ABILITY_TEST, FIGHT);
      ah_cost_exhaust(BOOST);
      ah_cost_discard_sibling(BOOST, AURA);
    }
    break;
  case AH_MODIFIERS:
    if (ah_ability == FIGHT) {
      /* 用了反应：弃掉的那个光环（占 1 个法术槽位）本次攻击仍算进去——已经进入这次检定了，
         加值和「至少 2 个 / 4 个」的伤害判定都按弃之前的槽位数（作者 12-14，卡文不写这句） */
      int32_t boosted = ah_state(KEY_BOOSTED) ? 1 : 0;
      int32_t filled = ah_q_filled_slots(AH_ARCANE) + boosted;
      ah_skill_bonus(AH_YOU, AH_COMBAT, filled + (boosted ? 2 : 0));
      if (filled >= 4) ah_damage_bonus(AH_YOU, 2);
      else if (filled >= 2) ah_damage_bonus(AH_YOU, 1);
    }
    break;
  case AH_USE_ABILITY:
    if (ah_ability == FIGHT) { ah_set_state(KEY_BOOSTED, 0); ah_set_state(KEY_ATTACKING, 1); ah_begin_fight(FIGHT); }
    if (ah_ability == BOOST) ah_set_state(KEY_BOOSTED, 1);
    break;
  case AH_PASSED:
    if (ah_ability == FIGHT) { ah_set_state(KEY_BOOSTED, 0); ah_set_state(KEY_ATTACKING, 0); ah_may_place_top_facedown(AURA); }
    break;
  case AH_FAILED:
    if (ah_ability == FIGHT) { ah_set_state(KEY_BOOSTED, 0); ah_set_state(KEY_ATTACKING, 0); }
    break;
  }
}

AH_CARDS({1, yongchun5})
