"""幻梦之力 mod：写卡用的公共小函数（JSON 自定义卡语言，见 Arkham/Custom/Ability.hs 开头的说明）。
入梦规则在核心 Arkham/Dreaming.hs；入梦相关步骤见 Arkham/Custom/Steps.hs 的 runDreamStep。"""

P = ":pod:"
def code(n): return f"{P}{n}"
def cc(n): return "c" + code(n)                      # 引擎 JSON 里卡号带 c 前缀
def tag(t, c=None): return {"tag": t} if c is None else {"tag": t, "contents": c}
def sub(wrapper, inner, c): return {"tag": wrapper, "contents": {"tag": inner, "contents": c}}
def push(msg): return {"push": msg}
def gv(n): return tag("Static", n)
def tip(key): return "$mod.pod.tooltips." + key      # 文字在 text.json（tooltips.<key>）
def label(key): return "$mod.pod.labels." + key      # 选项文字（labels.<key>）

YOU = tag("You")
# 步骤里的 You 是「当前行动的调查员」，不一定是用能力的人；步骤里一律用 ME（criteria 里用 YOU）
ME = tag("InvestigatorWithId", "$iid")
FREE = tag("Free")
WHEN, AFTER = "When", "After"
SELF = tag("AssetWithId", "$id")
SELF_SOURCE = tag("AssetSource", "$id")
CONTROLS_THIS = tag("ControlsThis")
YOUR_LOCATION = tag("LocationWithInvestigator", YOU)

# --- 入梦
DREAM = "custom:dream"                                # 梦境标记
DREAMING_CARD = "c:dreaming:001"                     # 入梦中的卡牌（核心的代理支援）
IDOL = cc(14028)                                     # 伯克鲁格神像：梦境可以移入、移出，如同入梦中的卡牌
def dreaming_of(who=YOU):
    """某人控制的入梦中的卡牌"""
    return tag("AssetMatches", [tag("AssetIs", DREAMING_CARD), tag("AssetControlledBy", who)])
DREAMING_YOURS = dreaming_of()
# 梦境「移动」的来源 / 目标：入梦中的卡牌，或伯克鲁格神像
def dream_holders_of(who=YOU):
    return tag("AssetMatches", [tag("AssetOneOf", [tag("AssetIs", DREAMING_CARD), tag("AssetIs", IDOL)]),
                                tag("AssetControlledBy", who)])
DREAM_HOLDERS_YOURS = dream_holders_of()
def with_dreams(m, at_least=1):
    return tag("AssetMatches", [m, tag("AssetWithTokens", [tag("GreaterThanOrEqualTo", gv(at_least)), DREAM])])
def dreams_on(aid):
    """表达式：一张支援上的梦境数"""
    return {"get": "token:" + DREAM, "kind": "asset", "of": aid}

# --- 能力类型
def action(n=1, *acts, cost=None):
    c = tag("ActionCost", n) if cost is None else tag("Costs", [tag("ActionCost", n)] + (cost if isinstance(cost, list) else [cost]))
    return {"tag": "ActionAbility", "actions": list(acts), "skillTypes": None, "cost": c}
def fast(cost=FREE): return {"tag": "FastAbility'", "cost": cost, "actions": []}
def reaction(window, cost=FREE): return {"tag": "ReactionAbility", "window": window, "cost": cost, "actions": []}
def forced(window): return {"tag": "ForcedAbility", "window": window}
def criteria(*cs): return cs[0] if len(cs) == 1 else tag("Criteria", list(cs))
def exists(kind, m):
    return {"asset": tag("AssetExists", m), "location": tag("LocationExists", m), "investigator": tag("InvestigatorExists", m),
            "treachery": tag("TreacheryExists", m), "enemy": tag("EnemyCriteria", tag("EnemyExists", m))}[kind]
def exhaust_cost(): return tag("ExhaustCost", tag("AssetTarget", "$id"))
def use_cost(use, n=1): return tag("UseCost", [SELF, use, n])
def resource_cost(n): return tag("ResourceCost", n)
def costs(*cs): return cs[0] if len(cs) == 1 else tag("Costs", list(cs))
def per_round(n=1): return tag("PlayerLimit", [tag("PerRound"), n])

# --- 修正、检定
def skill(s): return "Skill" + s.capitalize()
def skill_mod(s, n): return {"tag": "SkillModifier", "skillType": skill(s), "value": n}
def damage_dealt(n): return tag("DamageDealt", n)
def any_skill(n): return tag("AnySkillValue", n)

# --- 选择
def choose_from(kind, matcher, bind, steps, mode=None, label_key=None):
    spec = {"query": {"kind": kind, "matcher": matcher}, "bind": bind, "steps": steps}
    if label_key:
        spec["questionLabel"] = label(label_key)
    return {"chooseFrom": spec}
def choose(options, question=None):
    spec = {"options": options}
    if question:
        spec["questionLabel"] = label(question)
    return {"choose": spec}
def option(key, steps, cond=None):
    o = {"label": label(key), "steps": steps}
    if cond is not None:
        o["criteria"] = cond
    return o
def count(kind, m): return {"query": {"kind": kind, "matcher": m}, "mode": "count"}
def first(kind, m, bind): return {"query": {"kind": kind, "matcher": m}, "mode": "first", "bind": bind}
def when(cond, steps): return {"when": cond, "then": steps}

# --- 引擎消息
def take_damage(n=1, h=0, who="$iid"): return push(sub("InvestigatorMessage", "InvestigatorAssignDamage_", [who, "$source", tag("DamageAny"), n, h]))
def heal_damage(target, n): return push(sub("DamageMessage", "HealDamage_", [target, "$source", n]))
def heal_horror(target, n): return push(sub("HorrorMessage", "HealHorror_", [target, "$source", n]))
def place_tokens(target, token, n): return push(sub("TokenMessage", "PlaceTokens_", ["$source", target, token, n]))
def remove_tokens(target, token, n): return push(sub("TokenMessage", "RemoveTokens_", ["$source", target, token, n]))
def exhaust(target): return push({"tag": "ExhaustMessage", "contents": {"tag": "Exhaust_", "contents": {"exhaustionSource": "$source", "exhaustionTarget": target, "exhaustionThen": []}}})
def gain_resources(n, who="$iid"): return push(tag("TakeResources", [who, n, "$source", False]))
def discard_self(target_tag="AssetTarget"): return push(tag("Discard", [None, "$source", tag(target_tag, "$id")]))

# 入梦步骤（核心 runDreamStep）
def remove_dream(aid, n=1): return {"removeDream": {"from": aid, "amount": n}}
def move_dream(frm, to, n=1): return {"moveDream": {"from": frm, "to": to, "amount": n}}
def place_dream(aid, n=1, from_resources=False):
    d = {"on": aid, "amount": n}
    if from_resources:
        d["fromResources"] = True
    return {"placeDream": d}
def flip_facedown(aid, dreams): return {"flipFacedown": {"asset": aid, "dreams": dreams}}

def remove_dream_from_yours(who_matcher=ME, label_key="removeDreamFrom"):
    """移除（某人）控制的一张入梦中的卡牌上的 1 梦境"""
    return choose_from("asset", with_dreams(dreaming_of(who_matcher)), "d", [remove_dream("$d")], label_key=label_key)

IDOL_FULL = tag("AssetMatches", [tag("AssetIs", IDOL), tag("AssetWithTokens", [tag("GreaterThanOrEqualTo", gv(5)), DREAM])])
def move_dream_between_yours(label_from="moveDreamFrom", label_to="moveDreamTo", who=ME):
    """将你控制的一张入梦中的卡牌上的 1 梦境移动到你控制的另一张入梦中的卡牌上（伯克鲁格神像也算，神像最多 5 梦境）"""
    holders = dream_holders_of(who)
    return choose_from("asset", with_dreams(holders), "from", [
        choose_from("asset", tag("AssetMatches", [holders, tag("NotAsset", tag("AssetWithId", "$from")), tag("NotAsset", IDOL_FULL)]), "to",
                    [move_dream("$from", "$to")], label_key=label_to)], label_key=label_from)

# 「非弱点、非剧情、你控制的支援」（翻至背面朝上的对象；入梦中的卡牌本身已经背面朝上，不算）
def flippable_of(who=YOU):
    return tag("AssetMatches", [tag("AssetControlledBy", who), tag("NonWeaknessAsset"), tag("AssetNonStory"),
                                tag("NotAsset", tag("AssetIs", DREAMING_CARD))])
FLIPPABLE_YOURS = flippable_of()
def flip_one_of_yours(dreams, label_key="flipFacedown", who=ME):
    return choose_from("asset", flippable_of(who), "f", [flip_facedown("$f", dreams)], label_key=label_key)
