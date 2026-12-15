/* ahstd.wasm — mod 卡的函数库（第 2 版，docs/MOD-GENERIC-HOOKS.md）
 *
 * 输入：[api=2, 事件, 能力序号, 步骤, 选择, 指令字数] + mod 输出的稳定指令（[op, 参数个数, 参数…]，见 sdk/arkham_mod.h）
 * 输出：JSON {"messages": [...], "abilities": [...], "modifiers": {"you": [...], "self": [...]}, "state": [[k, v]], "queries": [...]}
 *
 * 消息、能力、修正都是引擎（Haskell）自己的 JSON 格式。引擎更新了格式，只改这里，跟游戏一起热更新；mod 不用重编。
 * 字符串里 $$ 开头的是占位符，核心换成真值（见 Arkham.External.Generic.resolvePure）：
 *   $$self 本卡 id、$$you 控制者、$$player 控制者的玩家、$$card 本卡卡号、$$sibling:N 同包第 N 张、
 *   $$fresh:K:id 新 id、$$fresh:K:card:N 同包第 N 张的新实例、$$q:K:I 第 K 个查询的第 I 个结果（#id、!facedown）。
 * 同一份输出里 K 不能重复；核心按 K 的次序抽随机数。
 */
#include <stdint.h>

#define API 2
#define BUF_BYTES (64 * 1024)

void *memcpy(void *d, const void *s, unsigned long n) { char *a = d; const char *b = s; while (n--) *a++ = *b++; return d; }
void *memset(void *d, int c, unsigned long n) { char *a = d; while (n--) *a++ = (char)c; return d; }

static int32_t io[BUF_BYTES / 4];
__attribute__((export_name("ah_buf"))) int32_t ah_buf(void) { return (int32_t)(intptr_t)io; }
__attribute__((export_name("ah_cap"))) int32_t ah_cap(void) { return BUF_BYTES; }

/* ---------- 拼字符串 ---------- */
typedef struct { char *p; int32_t n, cap, bad; } sb;

static char out_mem[BUF_BYTES];
static char part_mem[8][8192];

static void put(sb *b, const char *s) { while (*s) { if (b->n >= b->cap) { b->bad = 1; return; } b->p[b->n++] = *s++; } }
static void putn(sb *b, int32_t v) {
  char t[12]; int32_t i = 0; uint32_t u;
  if (v < 0) { put(b, "-"); u = (uint32_t)(-(int64_t)v); } else u = (uint32_t)v;
  do { t[i++] = (char)('0' + u % 10); u /= 10; } while (u);
  while (i) { char c[2] = {t[--i], 0}; put(b, c); }
}
static void sep(sb *b) { if (b->n > 0) put(b, ","); }
static sb mk(int32_t i) { sb b = {part_mem[i], 0, sizeof part_mem[i], 0}; return b; }
static void putsb(sb *b, const sb *x) { for (int32_t i = 0; i < x->n; i++) { if (b->n >= b->cap) { b->bad = 1; return; } b->p[b->n++] = x->p[i]; } }

/* ---------- 常用片段 ---------- */
#define SRC_SELF "{\"tag\":\"AssetSource\",\"contents\":\"$$self\"}"
#define TARGET_SELF "{\"tag\":\"AssetTarget\",\"contents\":\"$$self\"}"
#define YOU_MATCH "{\"tag\":\"You\"}"
#define NO_ACTIONS "{\"tag\":\"AndActions\",\"contents\":[]}"

static void ability_source(sb *b, int32_t n) { put(b, "{\"tag\":\"AbilitySource\",\"contents\":[" SRC_SELF ","); putn(b, n); put(b, "]}"); }

static const char *skill_name(int32_t s) {
  switch (s) { case 1: return "SkillWillpower"; case 2: return "SkillIntellect"; case 3: return "SkillCombat"; case 4: return "SkillAgility"; }
  return 0;
}
static const char *slot_name(int32_t s) {
  switch (s) { case 1: return "HandSlot"; case 2: return "ArcaneSlot"; case 3: return "AccessorySlot"; case 4: return "BodySlot"; case 5: return "AllySlot"; case 6: return "TarotSlot"; }
  return 0;
}

/* ---------- 能力 ---------- */
#define MAX_AB 16
typedef struct {
  int32_t n, kind, actions, hint, window, warg, limit_kind, limit_k;
  int32_t cost_res, cost_exhaust, cost_discard_sib;
} ab_t;
static ab_t abs_[MAX_AB];
static int32_t nab;

static ab_t *ab_get(int32_t n) {
  for (int32_t i = 0; i < nab; i++) if (abs_[i].n == n) return &abs_[i];
  if (nab >= MAX_AB) return 0;
  memset(&abs_[nab], 0, sizeof abs_[nab]);
  abs_[nab].n = n;
  return &abs_[nab++];
}

/* 费用：行动在前，其他跟在后面（同官方写法 ActionCost n <> …）。只有一项时不包 Costs。 */
static void cost_json(sb *b, const ab_t *a, int32_t actions) {
  sb parts[4]; int32_t np = 0; char mem[4][512];
  for (int32_t i = 0; i < 4; i++) { parts[i].p = mem[i]; parts[i].n = 0; parts[i].cap = 512; parts[i].bad = 0; }
  if (actions > 0) { put(&parts[np], "{\"tag\":\"ActionCost\",\"contents\":"); putn(&parts[np], actions); put(&parts[np], "}"); np++; }
  if (a->cost_res > 0) { put(&parts[np], "{\"tag\":\"ResourceCost\",\"contents\":"); putn(&parts[np], a->cost_res); put(&parts[np], "}"); np++; }
  if (a->cost_exhaust) { put(&parts[np], "{\"tag\":\"ExhaustCost\",\"contents\":" TARGET_SELF "}"); np++; }
  if (a->cost_discard_sib > 0) {
    put(&parts[np], "{\"tag\":\"DiscardAssetCost\",\"contents\":{\"tag\":\"AssetMatches\",\"contents\":[{\"tag\":\"AssetControlledBy\",\"contents\":" YOU_MATCH "},{\"tag\":\"AssetIs\",\"contents\":\"$$sibling:");
    putn(&parts[np], a->cost_discard_sib); put(&parts[np], "\"}]}}"); np++;
  }
  if (np == 0) { put(b, "{\"tag\":\"Free\"}"); return; }
  if (np == 1) { putsb(b, &parts[0]); return; }
  put(b, "{\"tag\":\"Costs\",\"contents\":[");
  for (int32_t i = 0; i < np; i++) { if (i) put(b, ","); putsb(b, &parts[i]); }
  put(b, "]}");
}

static void window_json(sb *b, const ab_t *a) {
  switch (a->window) {
  case 1: /* 本卡能力 warg 发起的检定里，揭示混沌标记后 */
    put(b, "{\"tag\":\"RevealChaosTokensDuringSkillTest\",\"contents\":[\"After\"," YOU_MATCH ",{\"tag\":\"SkillTestSourceMatches\",\"contents\":{\"tag\":\"SourceIs\",\"contents\":");
    ability_source(b, a->warg);
    put(b, "}},{\"tag\":\"AnyChaosToken\"}]}");
    break;
  default: put(b, "{\"tag\":\"NotAnyWindow\"}");
  }
}

static void ability_json(sb *b, const ab_t *a) {
  const char *hint = skill_name(a->hint);
  put(b, "{\"additionalCosts\":[],\"basic\":false,\"blocksIn\":null,\"canBeCancelled\":true,\"cardCode\":\"$$card\",\"chaosTokenEffects\":[],");
  put(b, "\"criteria\":");
  if (a->kind == 3) put(b, "{\"tag\":\"Criteria\",\"contents\":[{\"tag\":\"ControlsThis\"},{\"tag\":\"DuringSkillTest\",\"contents\":{\"tag\":\"AnySkillTest\"}}]}");
  else put(b, "{\"tag\":\"ControlsThis\"}");
  put(b, ",\"delayAdditionalCosts\":null,\"displayAs\":null,\"doesNotProvokeAttacksOfOpportunity\":null,\"evadeCriteriaOverride\":null,\"fightCriteriaOverride\":null,\"highlightFromWindow\":false,\"ignoreAllCosts\":false,\"index\":");
  putn(b, a->n);
  put(b, ",\"limit\":");
  if (a->limit_kind) {
    put(b, "{\"tag\":\"PlayerLimit\",\"contents\":[{\"tag\":\"");
    put(b, a->limit_kind == 1 ? "PerTestOrAbility" : "PerRound");
    put(b, "\"},"); putn(b, a->limit_k); put(b, "]}");
  } else if (a->kind == 4) put(b, "{\"tag\":\"PlayerLimit\",\"contents\":[{\"tag\":\"PerWindow\"},1]}"); /* 同引擎 defaultAbilityLimit */
  else put(b, "{\"tag\":\"NoLimit\"}");
  put(b, ",\"metadata\":null,\"nonBlocking\":false,\"requestor\":" SRC_SELF ",\"resultLabel\":null,\"skipForAll\":false,\"source\":" SRC_SELF ",\"target\":null,\"tooltip\":null,");
  put(b, "\"triggersSkillTest\":"); put(b, a->kind == 1 ? "true" : "false");
  put(b, ",\"type\":");
  switch (a->kind) {
  case 1: /* ➤ 攻击 */
    put(b, "{\"tag\":\"ActionAbility\",\"actions\":{\"tag\":\"SingleAction\",\"contents\":\"Fight\"},\"skillTypes\":{\"tag\":\"AbilitySkill\",\"contents\":\"SkillCombat\"},\"cost\":");
    cost_json(b, a, a->actions > 0 ? a->actions : 1); put(b, "}");
    break;
  case 2: /* ➤ */
    put(b, "{\"tag\":\"ActionAbility\",\"actions\":" NO_ACTIONS ",\"skillTypes\":null,\"cost\":");
    cost_json(b, a, a->actions > 0 ? a->actions : 1); put(b, "}");
    break;
  case 3: /* 快速（检定中） */
    put(b, "{\"tag\":\"FastAbility'\",\"cost\":"); cost_json(b, a, 0); put(b, ",\"actions\":" NO_ACTIONS "}");
    break;
  case 4: /* 反应 */
    put(b, "{\"tag\":\"ReactionAbility\",\"window\":"); window_json(b, a); put(b, ",\"cost\":"); cost_json(b, a, 0); put(b, ",\"actions\":" NO_ACTIONS "}");
    break;
  }
  put(b, ",\"wantsSkillTest\":");
  if (a->kind == 3 && hint) { put(b, "{\"tag\":\"YourSkillTest\",\"contents\":{\"tag\":\"SkillTestWants\",\"contents\":\""); put(b, hint); put(b, "\"}}"); }
  else put(b, "null");
  /* 同引擎的 defaultAbilityWindow：➤ = 你的行动中；快速 = 快速时机；反应 = 它的触发时机 */
  put(b, ",\"window\":");
  if (a->kind == 1 || a->kind == 2) put(b, "{\"tag\":\"DuringYourAction\",\"contents\":" YOU_MATCH "}");
  else if (a->kind == 3) put(b, "{\"tag\":\"FastPlayerWindow\"}");
  else if (a->kind == 4) window_json(b, a);
  else put(b, "{\"tag\":\"AnyWindow\"}");
  put(b, "}");
}

/* ---------- 主函数 ---------- */
__attribute__((export_name("ah_main"))) int32_t ah_main(int32_t in_len) {
  static int32_t in[BUF_BYTES / 4];
  int32_t words = in_len / 4, event, nops, fresh = 1, nq = 0;
  sb out = {out_mem, 0, sizeof out_mem, 0};
  sb msgs = mk(0), you = mk(1), self = mk(2), state = mk(3), queries = mk(4), abl = mk(5);
  if (words < 6) return -1;
  for (int32_t i = 0; i < words; i++) in[i] = io[i];
  if (in[0] != API) return -1;
  event = in[1];
  nops = in[5];
  if (6 + nops > words) return -1;
  nab = 0;

  for (int32_t i = 6; i + 1 < 6 + nops;) {
    int32_t op = in[i], argc = in[i + 1];
    const int32_t *a = in + i + 2;
    int32_t a0 = argc > 0 ? a[0] : 0, a1 = argc > 1 ? a[1] : 0, a2 = argc > 2 ? a[2] : 0;
    ab_t *ab;
    i += 2 + argc;
    switch (op) {
    case 1: if ((ab = ab_get(a0))) { ab->kind = 1; ab->actions = a1; } break;
    case 2: if ((ab = ab_get(a0))) { ab->kind = 2; ab->actions = a1; } break;
    case 3: if ((ab = ab_get(a0))) { ab->kind = 3; ab->hint = a1; } break;
    case 4: if ((ab = ab_get(a0))) { ab->kind = 4; ab->window = a1; ab->warg = a2; } break;
    case 5: if ((ab = ab_get(a0))) ab->cost_res = a1; break;
    case 7: if ((ab = ab_get(a0))) ab->cost_exhaust = 1; break;
    case 8: if ((ab = ab_get(a0))) ab->cost_discard_sib = a1; break;
    case 9: if ((ab = ab_get(a0))) { ab->limit_kind = 1; ab->limit_k = a1; } break;
    case 10: if ((ab = ab_get(a0))) { ab->limit_kind = 2; ab->limit_k = a1; } break;
    case 20: { /* 修正：技能 */
      const char *s = skill_name(a1);
      sb *t = a0 == 2 ? &self : &you;
      if (!s) break;
      sep(t); put(t, "{\"tag\":\"SkillModifier\",\"skillType\":\""); put(t, s); put(t, "\",\"value\":"); putn(t, a2); put(t, "}");
      break;
    }
    case 21: { /* 修正：伤害 */
      sb *t = a0 == 2 ? &self : &you;
      sep(t); put(t, "{\"tag\":\"DamageDealt\",\"contents\":"); putn(t, a1); put(t, "}");
      break;
    }
    case 30: { /* 加槽（同《暗影之书》3 级：入场前推 AddSlot，离场时引擎按来源收回） */
      const char *s = slot_name(a0);
      if (!s) break;
      for (int32_t k = 0; k < a1; k++) {
        sep(&msgs); put(&msgs, "{\"tag\":\"AddSlot\",\"contents\":[\"$$you\",\""); put(&msgs, s);
        put(&msgs, "\",{\"tag\":\"Slot\",\"source\":" SRC_SELF ",\"assets\":[]}]}");
      }
      break;
    }
    case 31: /* 发起攻击（同官方 0 级咏春棍：chooseFightEnemy sid iid (attrs.ability n)） */
      sep(&msgs);
      put(&msgs, "{\"tag\":\"FightMessage\",\"contents\":{\"tag\":\"ChooseFightEnemy_\",\"contents\":{\"chooseFightInvestigator\":\"$$you\","
                 "\"chooseFightEnemyMatcher\":{\"tag\":\"EnemyOneOf\",\"contents\":[{\"tag\":\"AnyEnemy\"},{\"tag\":\"EnemyHiddenInHand\",\"contents\":{\"tag\":\"InvestigatorWithId\",\"contents\":\"$$you\"}}]},"
                 "\"chooseFightSource\":");
      ability_source(&msgs, a0);
      put(&msgs, ",\"chooseFightTarget\":null,\"chooseFightSkillType\":\"SkillCombat\",\"chooseFightIsAction\":false,\"chooseFightPayCost\":false,"
                 "\"chooseFightOnlyChoose\":false,\"chooseFightOverride\":false,\"chooseFightSkillTest\":\"$$fresh:");
      putn(&msgs, fresh++);
      put(&msgs, ":id\",\"chooseFightDifficulty\":{\"tag\":\"DefaultChooseFightDifficulty\"}}}}");
      break;
    case 37: { /* 可以把牌库顶面朝下放成代理卡（同包第 a0 张）；a1 = 牌库顶查询的序号 */
      int32_t kcard = fresh++, kid = fresh++;
      sep(&msgs);
      put(&msgs, "{\"tag\":\"Ask\",\"contents\":[\"$$player\",{\"tag\":\"ChooseOne\",\"choices\":[{\"tag\":\"Label\",\"label\":\"$cards.label.extPlaceTopAsProxy\",\"messages\":[");
      put(&msgs, "{\"tag\":\"ObtainCard\",\"contents\":\"$$q:"); putn(&msgs, a1); put(&msgs, ":0#id\"},");
      put(&msgs, "{\"tag\":\"CreateAssetAt\",\"contents\":[\"$$fresh:"); putn(&msgs, kid); put(&msgs, ":id\",\"$$fresh:"); putn(&msgs, kcard);
      put(&msgs, ":card:"); putn(&msgs, a0); put(&msgs, "\",{\"tag\":\"InPlayArea\",\"contents\":\"$$you\"}]},");
      put(&msgs, "{\"tag\":\"PlaceUnderneath\",\"contents\":[{\"tag\":\"AssetTarget\",\"contents\":\"$$fresh:"); putn(&msgs, kid);
      put(&msgs, ":id\"},[\"$$q:"); putn(&msgs, a1); put(&msgs, ":0!facedown\"]]}");
      put(&msgs, "]},{\"tag\":\"Label\",\"label\":\"$label.doNothing\",\"messages\":[]}]}]}");
      break;
    }
    case 38: sep(&state); put(&state, "["); putn(&state, a0); put(&state, ","); putn(&state, a1); put(&state, "]"); break;
    case 50: { /* 查询：某种槽位有几个被占用 */
      const char *s = slot_name(a0);
      sep(&queries); put(&queries, "{\"value\":\"investigator\",\"field\":\"slots\",\"path\":[{\"pair\":\""); put(&queries, s ? s : "");
      put(&queries, "\"},{\"countWhere\":\"assets\"}]}"); nq++;
      break;
    }
    case 51: sep(&queries); put(&queries, "{\"value\":\"investigator\",\"field\":\"deck\"}"); nq++; break;
    case 52: sep(&queries); put(&queries, "{\"deckTop\":"); putn(&queries, a0); put(&queries, "}"); nq++; break;
    case 53: sep(&queries); put(&queries, "{\"value\":\"investigator\",\"field\":\"resources\"}"); nq++; break;
    default: break; /* 不认识的指令（更新的 mod 配旧函数库）：跳过 */
    }
  }
  (void)event; (void)nq;

  for (int32_t i = 0; i < nab; i++) { sep(&abl); ability_json(&abl, &abs_[i]); }

  put(&out, "{\"messages\":["); putsb(&out, &msgs);
  put(&out, "],\"abilities\":["); putsb(&out, &abl);
  put(&out, "],\"modifiers\":{\"you\":["); putsb(&out, &you); put(&out, "],\"self\":["); putsb(&out, &self);
  put(&out, "]},\"state\":["); putsb(&out, &state);
  put(&out, "],\"queries\":["); putsb(&out, &queries); put(&out, "]}");
  if (out.bad || msgs.bad || you.bad || self.bad || state.bad || queries.bad || abl.bad) return -1;
  memcpy(io, out_mem, (unsigned long)out.n);
  return out.n;
}
