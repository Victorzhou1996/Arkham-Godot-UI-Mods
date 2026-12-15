/* arkham_mod.h — 写 mod 卡用的头文件（第 2 版，docs/MOD-GENERIC-HOOKS.md）
 *
 * 一张卡就是一个函数：引擎每次来问（事件），卡用下面的 ah_ 函数说「要做什么」。
 * 这些函数只是记下「稳定指令」（编号只增不改）；把指令翻成引擎能执行的东西，是函数库 ahstd.wasm 的事，
 * 它跟着游戏更新，mod 不用重编。
 *
 * 规矩：不准用浮点；不准存状态（每次调用内存都复位）——要记的数用 ah_state / ah_set_state；
 *       要查局面用 ah_q_ 函数（第一次调用拿到 0，引擎算好以后会再调一次，这时拿到真值）。
 *
 * 用法：
 *   #include "arkham_mod.h"
 *   static void my_card(void) { switch (ah_event) { ... } }
 *   AH_CARDS({ 1, my_card }, { 3, other_card })      // 卡号 :<包名>:001、:<包名>:003
 *
 * 编译（clang）：--target=wasm32 -O2 -nostdlib -Wl,--no-entry -Wl,--export=__heap_base
 */
#ifndef ARKHAM_MOD_H
#define ARKHAM_MOD_H
#include <stdint.h>

#define AH_API 2

/* ---- 事件（引擎什么时候来问） ---- */
enum {
  AH_ENTER_PLAY = 1,  /* 入场 */
  AH_ABILITIES = 2,   /* 列能力（这里不能查局面） */
  AH_MODIFIERS = 3,   /* 算修正；ah_ability = 正在进行的检定来自本卡哪个能力，0 = 不是 */
  AH_USE_ABILITY = 4, /* 用能力 ah_ability */
  AH_PASSED = 5,      /* 本卡能力 ah_ability 发起的检定成功 */
  AH_FAILED = 6,      /* ……失败 */
  AH_RESUME = 7,      /* 续接：ah_step = 步骤号 */
};

/* ---- 常量 ---- */
enum { AH_WILLPOWER = 1, AH_INTELLECT = 2, AH_COMBAT = 3, AH_AGILITY = 4 };
enum { AH_HAND = 1, AH_ARCANE = 2, AH_ACCESSORY = 3, AH_BODY = 4, AH_ALLY = 5, AH_TAROT = 6 };
enum { AH_YOU = 1, AH_SELF = 2 }; /* 修正给谁：控制者 / 本卡 */
/* 反应能力的时机 */
enum {
  AH_W_AFTER_REVEAL_IN_ABILITY_TEST = 1, /* 本卡能力 arg 发起的检定里，揭示混沌标记后 */
};

/* ---- 稳定指令编号（只增不改；ahstd.wasm 按这个翻译） ---- */
enum {
  AH_OP_ABILITY_FIGHT = 1,      /* n, 行动数 */
  AH_OP_ABILITY_ACTION = 2,     /* n, 行动数 */
  AH_OP_ABILITY_FAST_TEST = 3,  /* n, 想要的技能（只做提示） */
  AH_OP_ABILITY_REACTION = 4,   /* n, 时机, 时机参数 */
  AH_OP_COST_RESOURCES = 5,     /* n, k */
  AH_OP_COST_EXHAUST = 7,       /* n */
  AH_OP_COST_DISCARD_SIBLING = 8, /* n, 同包第几张 */
  AH_OP_LIMIT_PER_TEST = 9,     /* n, k */
  AH_OP_LIMIT_PER_ROUND = 10,   /* n, k */
  AH_OP_MOD_SKILL = 20,         /* 给谁, 技能, k */
  AH_OP_MOD_DAMAGE = 21,        /* 给谁, k */
  AH_OP_ADD_SLOT = 30,          /* 槽位, k */
  AH_OP_BEGIN_FIGHT = 31,       /* n */
  AH_OP_MAY_PLACE_TOP_FACEDOWN = 37, /* 代理卡是同包第几张, 牌库顶查询的序号 */
  AH_OP_STATE_SET = 38,         /* 键, 值 */
  AH_OP_Q_FILLED_SLOTS = 50,    /* 槽位 */
  AH_OP_Q_DECK_SIZE = 51,
  AH_OP_Q_DECK_TOP = 52,        /* n */
  AH_OP_Q_RESOURCES = 53,
};

/* ---- 当前调用（ah_main 填好） ---- */
static int32_t ah_event, ah_card, ah_ability, ah_step, ah_choice;
static int32_t ah__nans, ah__nstate, ah__nq;
static const int32_t *ah__ans, *ah__state;
#define AH__CAP 4096
static int32_t ah__out[AH__CAP];
static int32_t ah__n, ah__overflow;

static void ah__emit(int32_t op, int32_t argc, int32_t a, int32_t b, int32_t c) {
  if (ah__n + 2 + argc > AH__CAP) { ah__overflow = 1; return; }
  ah__out[ah__n++] = op;
  ah__out[ah__n++] = argc;
  if (argc > 0) ah__out[ah__n++] = a;
  if (argc > 1) ah__out[ah__n++] = b;
  if (argc > 2) ah__out[ah__n++] = c;
}

/* ---- 能力（在 AH_ABILITIES 里说） ---- */
static inline void ah_fight_ability(int32_t n, int32_t actions) { ah__emit(AH_OP_ABILITY_FIGHT, 2, n, actions, 0); }
static inline void ah_action_ability(int32_t n, int32_t actions) { ah__emit(AH_OP_ABILITY_ACTION, 2, n, actions, 0); }
static inline void ah_fast_in_test(int32_t n, int32_t skill) { ah__emit(AH_OP_ABILITY_FAST_TEST, 2, n, skill, 0); }
static inline void ah_reaction(int32_t n, int32_t window, int32_t arg) { ah__emit(AH_OP_ABILITY_REACTION, 3, n, window, arg); }
static inline void ah_cost_resources(int32_t n, int32_t k) { ah__emit(AH_OP_COST_RESOURCES, 2, n, k, 0); }
static inline void ah_cost_exhaust(int32_t n) { ah__emit(AH_OP_COST_EXHAUST, 1, n, 0, 0); }
static inline void ah_cost_discard_sibling(int32_t n, int32_t sibling) { ah__emit(AH_OP_COST_DISCARD_SIBLING, 2, n, sibling, 0); }
static inline void ah_limit_per_test(int32_t n, int32_t k) { ah__emit(AH_OP_LIMIT_PER_TEST, 2, n, k, 0); }
static inline void ah_limit_per_round(int32_t n, int32_t k) { ah__emit(AH_OP_LIMIT_PER_ROUND, 2, n, k, 0); }

/* ---- 修正（在 AH_MODIFIERS 里说） ---- */
static inline void ah_skill_bonus(int32_t who, int32_t skill, int32_t k) { if (k) ah__emit(AH_OP_MOD_SKILL, 3, who, skill, k); }
static inline void ah_damage_bonus(int32_t who, int32_t k) { if (k) ah__emit(AH_OP_MOD_DAMAGE, 2, who, k, 0); }

/* ---- 效果 ---- */
static inline void ah_add_slot(int32_t slot, int32_t k) { ah__emit(AH_OP_ADD_SLOT, 2, slot, k, 0); }
static inline void ah_begin_fight(int32_t n) { ah__emit(AH_OP_BEGIN_FIGHT, 1, n, 0, 0); }
static inline void ah_set_state(int32_t key, int32_t value) { ah__emit(AH_OP_STATE_SET, 2, key, value, 0); }

/* ---- 查询：返回结果；第一次调用还没有结果时是 0 ---- */
static int32_t ah__query(int32_t op, int32_t argc, int32_t a) {
  int32_t k = ah__nq++;
  ah__emit(op, argc, a, 0, 0);
  return k < ah__nans ? ah__ans[k] : 0;
}
static inline int32_t ah_q_filled_slots(int32_t slot) { return ah__query(AH_OP_Q_FILLED_SLOTS, 1, slot); }
static inline int32_t ah_q_deck_size(void) { return ah__query(AH_OP_Q_DECK_SIZE, 0, 0); }
static inline int32_t ah_q_resources(void) { return ah__query(AH_OP_Q_RESOURCES, 0, 0); }

/* 「你可以将你牌库顶的1张卡牌正面朝下放到你的游戏区域，作为 <同包第 proxy 张>」（牌库空就什么都不做） */
static inline void ah_may_place_top_facedown(int32_t proxy) {
  int32_t q = ah__nq;
  if (ah__query(AH_OP_Q_DECK_TOP, 1, 1) > 0) ah__emit(AH_OP_MAY_PLACE_TOP_FACEDOWN, 2, proxy, q, 0);
}

/* ---- 本卡计数（存档、撤回、联机自动带上） ---- */
static inline int32_t ah_state(int32_t key) {
  for (int32_t i = 0; i < ah__nstate; i++)
    if (ah__state[2 * i] == key) return ah__state[2 * i + 1];
  return 0;
}

/* ---- 入口 ---- */
typedef struct { int32_t number; void (*run)(void); } ah_card_entry;

#define AH__BUF_BYTES 32768
#define AH_CARDS(...)                                                                     \
  static const ah_card_entry ah__cards[] = {__VA_ARGS__};                                  \
  static int32_t ah__buf[AH__BUF_BYTES / 4];                                               \
  __attribute__((export_name("ah_buf"))) int32_t ah_buf(void) { return (int32_t)(intptr_t)ah__buf; } \
  __attribute__((export_name("ah_cap"))) int32_t ah_cap(void) { return AH__BUF_BYTES; }   \
  __attribute__((export_name("ah_main"))) int32_t ah_main(int32_t in_len) {               \
    static int32_t in[AH__BUF_BYTES / 4];                                                  \
    int32_t words = in_len / 4;                                                            \
    if (words < 8) return -1;                                                              \
    for (int32_t i = 0; i < words; i++) in[i] = ah__buf[i];                                \
    if (in[0] != AH_API) return -1;                                                        \
    ah_card = in[1]; ah_event = in[2]; ah_ability = in[3]; ah_step = in[4]; ah_choice = in[5]; \
    ah__nans = in[6]; ah__nstate = in[7];                                                  \
    if (8 + ah__nans + 2 * ah__nstate > words) return -1;                                  \
    ah__ans = in + 8; ah__state = in + 8 + ah__nans;                                       \
    ah__n = 0; ah__nq = 0; ah__overflow = 0;                                               \
    for (uint32_t i = 0; i < sizeof ah__cards / sizeof ah__cards[0]; i++)                  \
      if (ah__cards[i].number == ah_card) { ah__cards[i].run(); break; }                   \
    if (ah__overflow) return -1;                                                           \
    for (int32_t i = 0; i < ah__n; i++) ah__buf[i] = ah__out[i];                           \
    return ah__n * 4;                                                                      \
  }

#endif
