"""《睡谷传说》卡牌行为（JSON，自定义卡语言：docs/MOD-SCENARIO-SLEEPY-HOLLOW.md §6）。
照核心里的 Haskell 版逐张翻（library/Arkham/Homebrew/TheLegendOfSleepyHollow）。gen.py 读这里的 LOGIC。"""

P = ":slh:"
def code(n): return f"{P}{n:03d}"
def cc(n): return "c" + code(n)
def gv(n, per=False): return {"tag": "PerPlayer" if per else "Static", "contents": n}
def tag(t, c=None): return {"tag": t} if c is None else {"tag": t, "contents": c}
def sub(wrapper, inner, c):
    """分组的消息：引擎 JSON 里 PlaceTokens 实际是 TokenMessage 里套 PlaceTokens_"""
    return {"tag": wrapper, "contents": {"tag": inner, "contents": c}}

# --- 常用积木
HERE = tag("Here")
def action(n=1, *acts): return {"tag": "ActionAbility", "actions": list(acts), "cost": tag("ActionCost", n)}
def criteria(*cs): return cs[0] if len(cs) == 1 else tag("Criteria", list(cs))
def per_turn(): return tag("PlayerLimit", [tag("PerTurn"), 1])
def push(msg): return {"push": msg}
def memory(name): return push(tag("Remember", tag("HomebrewScenarioLogKey", "slh." + name)))
YOU = tag("You")
def at_most(n): return tag("LessThanOrEqualTo", gv(n))
SELF_LOC = tag("LocationWithId", "$id")
def loc_is(n): return tag("LocationIs", cc(n))
def enemy_is(n): return tag("EnemyIs", cc(n))
def skill(s): return "Skill" + s.capitalize()
GEIST = tag("EnemyWithTrait", "Geist")
PLAYERS = {"query": {"kind": "investigator", "matcher": tag("Anyone")}, "mode": "count"}
TWO_IF_3P = {"add": [1, {"min": [1, {"max": [0, {"subtract": [PLAYERS, 2]}]}]}]}   # 1–2 人 1，3–4 人 2
def count(kind, matcher): return {"query": {"kind": kind, "matcher": matcher}, "mode": "count"}
def after_test(passed, steps, by=None):
    """检定结束后的处理（Haskell 卡的 PassedThisSkillTest / FailedThisSkillTestBy）：onSuccess/onFailure 的步骤是检定开始时
    就算好的，要看检定后的局面（差几点、手牌）只能听这条消息。$0 是检定的人，$5 是差/超几点。"""
    return {"on": "PassedSkillTest" if passed else "FailedSkillTest",
            "requires": [[{"field": "tag", "of": "$3"}, "SkillTestInitiatorTarget"]],
            "steps": [{"let": "iid", "be": "$0"}] + steps}
def tip(key): return "$theLegendOfSleepyHollow.scenario.tooltips." + key
def amount(label, name, lo, hi, steps, ability=1):
    """和 Haskell 卡的 chooseAmount 一样的「选一个数」问题；回答在 steps 里，数绑成 $name（去掉 $）"""
    return {"request": {"chooseAmount": {"label": "$theLegendOfSleepyHollow.scenario." + label, "name": "$" + name,
                                         "min": lo, "max": hi, "vars": {"count": hi}},
                        "on": "ResolveAmounts", "steps": [{"let": "iid", "be": "$0"},
                                                          {"let": "source", "be": tag("AbilitySource", ["$source", ability])}] + steps}}

def haunted(*steps): return {"type": tag("Haunted"), "steps": list(steps)}

LOGIC = {}

# 006 范塔塞尔农庄：行动（每回合限一次，手牌和资源都 ≤2）：抽 1 张牌、获得 1 资源。谈判：花任意资源，意志检定（7 − 花的一半），成功记「询问了范布伦特的仆人」
LOGIC[6] = {"_abilities": [
    {"type": action(1), "limit": per_turn(), "tooltip": tip("vanTasselFarmstead.hospitality"),
     "criteria": criteria(HERE, tag("InvestigatorExists", tag("InvestigatorMatches", [YOU, tag("HandWith", tag("LengthIs", at_most(2))), tag("InvestigatorWithResources", at_most(2))]))),
     "steps": [{"draw": {"amount": 1}}, push(tag("TakeResources", ["$iid", 1, "$source", False]))]},
    {"type": action(1, "Parley"), "criteria": HERE, "tooltip": tip("vanTasselFarmstead.parley"), "triggersSkillTest": True,
     "steps": [
         {"let": "resources", "be": {"get": "InvestigatorResources", "kind": "investigator", "of": "$iid"}},
         amount("vanTasselFarmstead.label.resourcesToSpend", "resources", 0, "$resources", [
             push(tag("SpendResources", ["$iid", "$resources"])),
             {"parley": {"target": tag("LocationTarget", "$id"), "skill": skill("willpower"),
                         "difficulty": {"max": [0, {"subtract": [7, {"divide": ["$resources", 2]}]}]},
                         "onSuccess": {"steps": [memory("InterviewedVanBruntsStaff")]}}}], ability=2)]},
]}

# 007 安德烈少校之树：闹鬼：到你下回合开始前所有技能 −1。行动：撤离
LOGIC[7] = {"_abilities": [
    haunted({"windowModifier": {"window": tag("EffectNextTurnWindow", "$iid"), "target": tag("InvestigatorTarget", "$iid"),
                                "modifiers": [tag("AnySkillValue", -1)]}}),
    {"type": action(1, "Resign"), "index": 99, "criteria": tag("OnLocation", SELF_LOC), "tooltip": tip("majorAndresTree.resign")},   # 引擎自带的撤离（地点 99 号能力）
]}

# 008 威利沼泽：闹鬼：失去 1 资源；检定失败 ≥2 再受 1 恐惧。行动：智力或意志检定（6 − 全场地点毁灭），成功记「研究了骑士的路线」
FAILED_BY = {"subtract": [0, {"skillTest": "margin"}]}   # 失败差几点（成功时为负）
LOGIC[8] = {"_abilities": [
    haunted(push(tag("LoseResources", ["$iid", "$source", 1])),
            {"when": {"gte": [FAILED_BY, 2]}, "then": [push(sub("InvestigatorMessage", "InvestigatorAssignDamage_", ["$iid", "$source", tag("DamageAny"), 0, 1]))]}),
    {"type": action(1), "criteria": HERE, "steps": [
        {"let": "doom", "be": {"sum": {"map": "LocationDoom", "kind": "location", "of": {"query": {"kind": "location", "matcher": tag("Anywhere")}}}}},
        {"test": {"skills": [skill("intellect"), skill("willpower")], "skill": skill("intellect"), "target": tag("LocationTarget", "$id"),
                  "difficulty": {"max": [0, {"subtract": [6, "$doom"]}]},
                  "onSuccess": {"steps": [memory("StudiedTheHorsemansPath")]}}}]},
]}

# 009 荒废校舍：闹鬼：选 1 张手牌弃掉。行动（团队花每人 1 线索）：记「读了睡谷的历史」
LOGIC[9] = {"_abilities": [
    haunted(push(tag("DiscardFromHand", {"discardAmount": 1, "discardFilter": tag("AnyCard"), "discardInvestigator": "$iid", "discardSource": "$source", "discardStrategy": "DiscardChoose", "discardThen": None, "discardTarget": None}))),
    {"type": {"tag": "ActionAbility", "actions": [], "cost": tag("Costs", [tag("ActionCost", 1), tag("GroupClueCost", [gv(1, True), tag("Anywhere")])])},
     "criteria": HERE, "steps": [memory("ReadTheHollowsHistory")]},
]}

# 010 老荷兰教堂：无头骑士不能进入。行动：智力检定（2 + 这里剩的线索），成功记「得知了骑士的名字」
LOGIC[10] = {
    "_modifiers": [{"kind": "enemy", "matcher": enemy_is(12), "modifiers": [tag("CannotEnter", "$id")]}],
    "_abilities": [{"type": action(1), "criteria": HERE, "steps": [
        {"test": {"skill": skill("intellect"), "difficulty": {"add": [2, {"get": "LocationClues", "kind": "location", "of": "$id"}]},
                  "target": tag("LocationTarget", "$id"),
                  "onSuccess": {"steps": [memory("LearnedTheHorsemansName")]}}}]}],
}

# 011 白原：闹鬼：受 1 伤害。强制（揭示后）：从遭遇牌堆找 1 个灵体敌人在这里生成（3–4 人时 2 个）。行动：战斗或敏捷检定（4 + 2×这里的灵体），成功记「找回了骑士的头颅」
LOGIC[11] = {"_abilities": [
    haunted(push(sub("InvestigatorMessage", "InvestigatorAssignDamage_", ["$iid", "$source", tag("DamageAny"), 1, 0]))),
    {"type": tag("ForcedAbility", {"window": tag("RevealLocation", [tag("After"), tag("Anyone"), SELF_LOC])}),
     "steps": [{"repeat": {"times": TWO_IF_3P,
                           "steps": [push(tag("FindEncounterCard", ["$iid", tag("LocationTarget", "$id"), [tag("FromEncounterDeck"), tag("FromEncounterDiscard")], tag("CardMatches", [tag("CardWithType", "EnemyType"), tag("CardWithTrait", "Geist")]), "LeadChooses"]))]}},
               ]},
    {"type": action(1), "criteria": HERE, "steps": [
        {"let": "geists", "be": count("enemy", tag("EnemyMatchAll", [GEIST, tag("EnemyAt", SELF_LOC)]))},
        {"test": {"skills": [skill("combat"), skill("agility")], "skill": skill("combat"), "target": tag("LocationTarget", "$id"),
                  "difficulty": {"add": [4, {"multiply": [2, "$geists"]}]},
                  "onSuccess": {"steps": [memory("RecoveredTheHorsemansSkull")]}}}]},
],
    # 找到的是 EncounterCard，SpawnEnemyAt 要的是 Card（Haskell 版 spawnEnemyAt_ 里 fetchCard 包了一层）
    "_handlers": [{"on": "FoundEncounterCard", "steps": [push(tag("SpawnEnemyAt", [tag("EncounterCard", "$2"), "$id"]))]}],
}

# ======================================================================
# 共用
SELF_ENEMY = tag("EnemyWithId", "$id")
SELF_TREACHERY = tag("TreacheryWithId", "$id")
HORSEMAN = enemy_is(12)
HORSEMAN_ANYWHERE = tag("IncludeOutOfPlayEnemy", HORSEMAN)
SKULL = enemy_is(19)
def doomed(loc_matcher):
    """「算作有毁灭」：真有毁灭，或者断头头颅在那里（只给敌人、诡计的效果用）"""
    return tag("LocationMatchAll", [loc_matcher, tag("LocationMatchAny", [ANY_DOOM_L, tag("LocationWithEnemy", SKULL)])])
ANY_DOOM_L = tag("LocationWithDoom", tag("GreaterThan", gv(0)))
YOUR_LOCATION = tag("LocationWithInvestigator", YOU)
WITCH_HERE = tag("EnemyMatchAll", [tag("EnemyAt", YOUR_LOCATION), tag("ExhaustedEnemy"), tag("EnemyWithTrait", "Witch")])
def exists(kind, matcher): return {"kind": kind, "matcher": matcher}
def surge(): return push(tag("GainSurge", ["$source", tag("TreacheryTarget", "$id")]))
def discard_self(): return push(tag("Discard", [None, "$source", tag("TreacheryTarget", "$id")]))
def damage(n=1, horror=0): return push(sub("InvestigatorMessage", "InvestigatorAssignDamage_", ["$iid", "$source", tag("DamageAny"), n, horror]))
def horror(n=1): return damage(0, n)
def random_discard(n=1):
    return push(tag("DiscardFromHand", {"discardAmount": n, "discardFilter": tag("AnyCard"), "discardInvestigator": "$iid", "discardSource": "$source", "discardStrategy": "DiscardRandom", "discardThen": None, "discardTarget": None}))
def choose_discard(n=1):
    return push(tag("DiscardFromHand", {"discardAmount": n, "discardFilter": tag("AnyCard"), "discardInvestigator": "$iid", "discardSource": "$source", "discardStrategy": "DiscardChoose", "discardThen": None, "discardTarget": None}))
def threat_area_unless_dup(n):
    """「若你的威胁区已有同名卡，获得涌现；否则放进你的威胁区」"""
    return [{"if": exists("treachery", tag("TreacheryMatches", [tag("TreacheryInThreatAreaOf", YOU), tag("TreacheryIs", cc(n)), tag("NotTreachery", SELF_TREACHERY)])),
             "then": [surge()],
             "else": [{"place": {"target": tag("TreacheryTarget", "$id"), "placement": tag("InThreatArea", "$iid")}}]}]
IN_MY_THREAT = tag("InThreatAreaOf", YOU)
def find_encounter(matcher, target):
    return push(tag("FindEncounterCard", ["$iid", target, [tag("FromEncounterDeck"), tag("FromEncounterDiscard")], matcher, "LeadChooses"]))
def create_treachery_from_found(placement):
    """FoundEncounterCard 的处理：把找到的卡作为诡计放到 placement"""
    return [{"random": {"bind": "tid"}}, push(tag("CreateTreacheryAt", ["$tid", tag("EncounterCard", "$2"), placement]))]

# 012 无头骑士（独特）：猎物 = 敏捷最低。强制（将被击败时，场景 3 时失效）：取消击败，治疗全部伤害，弃掉附着的诡计，移出场外。
#     反应（你闪避他之后，受 1 恐惧作为费用）：记「凝视了骑士的灵魂」
IGNORE_FORCED = tag("ScenarioModifier", "slh.ignoreTheHorsemansForcedEffect")
LOGIC[12] = {
    "prey": tag("Prey", tag("InvestigatorWithLowestSkill", [skill("agility"), tag("UneliminatedInvestigator")])),
    "_abilities": [
        {"type": tag("ForcedAbility", {"window": tag("EnemyWouldBeDefeated", [tag("When"), SELF_ENEMY])}),
         "criteria": tag("Negate", tag("SelfHasModifier", IGNORE_FORCED)),
         "steps": [{"cancelEnemyDefeat": "$id"},
                   push(sub("DamageMessage", "HealAllDamage_", [tag("EnemyTarget", "$id"), "$source"])),
                   {"forEach": {"query": {"kind": "treachery", "matcher": tag("TreacheryIsAttachedTo", tag("EnemyTarget", "$id"))}, "bind": "t",
                                "steps": [push(tag("Discard", [None, "$source", tag("TreacheryTarget", "$t")]))]}},
                   {"place": {"target": tag("EnemyTarget", "$id"), "placement": tag("OutOfPlay", "SetAsideZone")}}]},
        {"type": tag("ReactionAbility", {"window": tag("EnemyEvaded", [tag("After"), YOU, SELF_ENEMY]), "cost": tag("HorrorCost", ["$source", tag("YouTarget"), 1])}),
         "steps": [memory("GazedIntoTheHorsemansSoul")]},
    ]}

# 018 断头的受害者：所在地点「算作有毁灭」时不能被交战。所在地点获得「闹鬼——受 1 恐惧」
LOGIC[18] = {
    "_modifiers": [{"kind": "enemy", "matcher": SELF_ENEMY, "modifiers": [tag("CannotBeEngaged")],
                    "if": [exists("location", doomed(tag("LocationWithId", "$location")))]}],
    "_abilities": [dict(haunted(horror(1)), proxy=tag("LocationSource", "$location"))],
}

# 019 断头头颅：所在地点已有（真）毁灭时失去疏远、+2 战斗、获得警觉。谈判（与它交战时）：智力 3，成功记「听了受害者的故事」，失败它攻击你。
#     （「所在地点算作有毁灭」在 doomed() 里）
LOGIC[19] = {
    "_modifiers": [{"kind": "enemy", "matcher": SELF_ENEMY,
                    "modifiers": [tag("RemoveKeyword", tag("Aloof")), tag("EnemyFight", 2), tag("AddKeyword", tag("Alert"))],
                    "if": [exists("location", tag("LocationMatchAll", [tag("LocationWithId", "$location"), ANY_DOOM_L]))]}],
    "_abilities": [{"type": action(1, "Parley"),
                    "criteria": tag("InvestigatorExists", tag("InvestigatorMatches", [YOU, tag("InvestigatorEngagedWith", SELF_ENEMY)])),
                    "steps": [{"parley": {"target": tag("EnemyTarget", "$id"), "skill": skill("intellect"), "difficulty": 3,
                                          "onSuccess": {"steps": [memory("ListenedToAVictimsStory")]},
                                          "onFailure": {"steps": [{"attack": {"enemy": "$id"}}]}}}]}],
}

# 020 黑森幽灵：与它交战的调查员手牌 ≤2 时，+1 伤害并获得报复
LOGIC[20] = {"_modifiers": [{"kind": "enemy", "matcher": SELF_ENEMY,
                             "modifiers": [tag("DamageDealt", 1), tag("AddKeyword", tag("Retaliate"))],
                             "if": [exists("investigator", tag("InvestigatorMatches", [tag("InvestigatorEngagedWith", SELF_ENEMY), tag("HandWith", tag("LengthIs", at_most(2)))]))]}]}

# 025 神秘女巫：猎物 = 意志最低。强制（你在它所在地点、揭示骷髅/异教徒/石板/古神/自动失败时）：随机弃 1 张牌。
#     反应（它被击败后）：记「审问了年长的女巫」
LOGIC[25] = {
    "prey": tag("Prey", tag("InvestigatorWithLowestSkill", [skill("willpower"), tag("UneliminatedInvestigator")])),
    "_abilities": [
        {"type": tag("ForcedAbility", {"window": tag("RevealChaosToken", [tag("When"), YOU, tag("ChaosTokenMatchesAny", [tag("ChaosTokenFaceIs", f) for f in ["Skull", "Cultist", "Tablet", "ElderThing", "AutoFail"]])])}),
         "criteria": tag("InvestigatorExists", tag("InvestigatorMatches", [YOU, tag("InvestigatorAt", tag("LocationWithEnemy", SELF_ENEMY))])),
         "steps": [random_discard(1)]},
        {"type": tag("ReactionAbility", {"window": tag("EnemyDefeated", [tag("After"), tag("Anyone"), tag("ByAny"), SELF_ENEMY]), "cost": tag("Free")}),
         "steps": [memory("InterrogatedAnElderWitch")]},
    ]}

# 027 空谷女巫：强制（轮结束时）：在它身上放 1 毁灭。强制（它攻击你之后，你威胁区没有诅咒时）：找 1 张诅咒诡计放进你的威胁区
LOGIC[27] = {
    "_abilities": [
        {"type": tag("ForcedAbility", {"window": tag("RoundEnds", tag("When"))}),
         "steps": [push(sub("TokenMessage", "PlaceTokens_", ["$source", tag("EnemyTarget", "$id"), "Doom", 1]))]},
        {"type": tag("ForcedAbility", {"window": tag("EnemyAttacks", [tag("After"), YOU, tag("AnyEnemyAttack"), SELF_ENEMY])}),
         "criteria": tag("Negate", tag("TreacheryExists", tag("TreacheryMatches", [tag("TreacheryWithTrait", "Curse"), tag("TreacheryInThreatAreaOf", YOU)]))),
         "steps": [find_encounter(tag("CardMatches", [tag("CardWithType", "TreacheryType"), tag("CardWithTrait", "Curse")]), tag("EnemyTarget", "$id"))]},
    ],
    "_handlers": [{"on": "FoundEncounterCard", "steps": create_treachery_from_found(tag("InThreatArea", "$0"))}],
}

# ---------------------------------------------------------------------- 诡计
# 015 被诅咒的空谷：显现：你的地点已有一张就涌现，否则附着到你的地点。所在地点获得「闹鬼——在被诅咒的空谷上放 1 毁灭」。
#     反应（你在这里击败灵体后）：弃掉它
LOGIC[15] = {
    "_onRevelation": [{"withLocationOf": {"of": "$iid", "bind": "lid", "steps": [
        {"if": exists("treachery", tag("TreacheryMatches", [tag("TreacheryAt", tag("LocationWithId", "$lid")), tag("TreacheryIs", cc(15)), tag("NotTreachery", SELF_TREACHERY)])),
         "then": [surge()],
         "else": [{"place": {"target": tag("TreacheryTarget", "$id"), "placement": tag("AttachedToLocation", "$lid")}}]}]}}],
    "_abilities": [
        dict(haunted(push(sub("TokenMessage", "PlaceTokens_", ["$source", tag("TreacheryTarget", "$id"), "Doom", 1]))), proxy=tag("LocationSource", "$location")),
        {"type": tag("ReactionAbility", {"window": tag("IfEnemyDefeated", [tag("After"), YOU, tag("ByAny"), tag("EnemyMatchAll", [GEIST, tag("EnemyWasAt", tag("LocationWithId", "$location"))])]), "cost": tag("Free")}),
         "steps": [discard_self()]},
    ]}

# 016 被蛊惑：在你威胁区时你检定中第一个匹配图标不算。显现：已有就涌现，否则放进威胁区。行动：意志 3（你所在地点有横置的女巫则自动成功），成功弃掉
def break_test(n):
    return [{"if": exists("enemy", WITCH_HERE),
             "then": [{"test": {"skill": skill("willpower"), "difficulty": 3, "modifiers": [tag("SkillTestAutomaticallySucceeds")], "onSuccess": {"steps": [discard_self()]}}}],
             "else": [{"test": {"skill": skill("willpower"), "difficulty": 3, "onSuccess": {"steps": [discard_self()]}}}]}]
# 威胁区/控制者的修正：Haskell 版直接给那位调查员（inThreatAreaGets / controllerGets），被击败了也照给；
# 按 matcher 查调查员时默认跳过已击败的，所以包一层 IncludeEliminated
LOGIC[16] = {
    "_onRevelation": threat_area_unless_dup(16),
    "_modifiers": [{"kind": "investigator", "matcher": tag("IncludeEliminated", tag("HasMatchingTreachery", SELF_TREACHERY)), "modifiers": [tag("FewerMatchingIcons", 1)]}],
    "_abilities": [{"type": action(1), "criteria": IN_MY_THREAT, "steps": break_test(16)}],
}

# 017 滋长的邪恶：显现：附着到无头骑士（他在场外也行）。附着 1/2/3 张时，骑士依次获得：+1 伤害 +1 战斗 / +1 恐惧 +1 闪避 / 报复和警觉。
#     （每张按自己在已附着的几张里排第几给对应那一档，总和和「数张数」一样）
ATTACHED_EVIL = {"query": {"kind": "treachery", "matcher": tag("TreacheryMatches", [tag("TreacheryIs", cc(17)), tag("TreacheryIsAttachedTo", tag("EnemyTarget", "$horseman"))])}}
LOGIC[17] = {
    "_onRevelation": [{"query": {"kind": "enemy", "matcher": HORSEMAN_ANYWHERE}, "mode": "first", "bind": "horseman"},
                      {"when": {"ne": ["$horseman", None]}, "then": [{"place": {"target": tag("TreacheryTarget", "$id"), "placement": tag("AttachedToEnemy", "$horseman")}}]}],
    # 和 Haskell 版一样：只由附着的第一张（按 id 排序）给，档数看附着了几张：1 张 +1 战斗 +1 伤害；2 张再 +1 躲避 +1 恐惧；3 张再加反击、警觉
    "_modifiers": [
        {"kind": "enemy", "matcher": HORSEMAN, "let": [{"name": "horseman", "be": {"first": {"query": {"kind": "enemy", "matcher": HORSEMAN_ANYWHERE}}}},
                                                       {"name": "mine", "be": ATTACHED_EVIL}],
         "if": [{"eq": ["$id", {"first": "$mine"}]}, {"gte": [{"count": "$mine"}, n]}], "modifiers": mods}
        for n, mods in [(1, [tag("DamageDealt", 1), tag("EnemyFight", 1)]),
                        (2, [tag("HorrorDealt", 1), tag("EnemyEvade", 1)]),
                        (3, [tag("AddKeyword", tag("Retaliate")), tag("AddKeyword", tag("Alert"))])]],
}

# 021 飞来的南瓜：显现：敏捷 3（你的地点「算作有毁灭」时难度 +1 且有危险）。失败：受 1 伤害，把手牌里非弱点的牌洗回牌库，再抽同样张数
PUMPKIN_FAIL = [damage(1),
                {"query": {"kind": "card", "matcher": tag("ExtendedCardMatches", [tag("InHandOf", ["NotForPlay", YOU]), tag("BasicCardMatch", tag("NonWeakness"))])}, "bind": "hand"},
                push(tag("ShuffleCardsIntoDeck", [tag("InvestigatorDeck", "$iid"), "$hand"])),
                {"draw": {"amount": {"count": "$hand"}}}]
LOGIC[21] = {
    "_modifiers": [{"kind": "card", "matcher": tag("CardWithId", "$cardId"), "modifiers": [tag("AddKeyword", tag("Peril"))],
                    "if": [exists("location", doomed(YOUR_LOCATION))]}],
    "_onRevelation": [{"if": exists("location", doomed(YOUR_LOCATION)),
                       "then": [{"test": {"skill": skill("agility"), "difficulty": 4, "revelation": True}}],
                       "else": [{"test": {"skill": skill("agility"), "difficulty": 3, "revelation": True}}]}],
    "_handlers": [after_test(False, PUMPKIN_FAIL)],
}

# 022 隐约的幽魂：显现：你的地点上每个闹鬼能力，选「以 0 技能值结算它」或「弃 1 张牌」；没有闹鬼就涌现。之后手牌 ≤2 受 1 恐惧
HAUNTED_HERE = tag("AbilityMatches", [tag("HauntedAbility"), tag("AbilityOnLocation", YOUR_LOCATION)])
LOGIC[22] = {"_onRevelation": [
    {"if": {"kind": "ability", "matcher": HAUNTED_HERE},
     # orDiscard：每个闹鬼能力问一次「结算它 / 弃 1 张牌」，闹鬼不是能「发动」的能力也照样结算（核心 Custom/Steps runActivateAbility，12-15）
     "then": [{"activateAbility": {"matcher": HAUNTED_HERE, "orDiscard": True,
                                   "discardLabel": "$theLegendOfSleepyHollow.scenario.loomingSpirit.label.discard"}},
              {"when": exists("investigator", tag("InvestigatorMatches", [YOU, tag("HandWith", tag("LengthIs", at_most(2)))])), "then": [horror(1)]}],
     "else": [surge()]}]}

# 023 骑士的标记：在你威胁区时你不能发动地点、敌人上的行动和反应能力。显现：已有就涌现，否则进威胁区。
#     行动：敏捷 3，失败无头骑士（在哪都行）攻击你；检定结束后弃掉它
LOGIC[23] = {
    "_onRevelation": threat_area_unless_dup(23),
    "_modifiers": [{"kind": "investigator", "matcher": tag("IncludeEliminated", tag("HasMatchingTreachery", SELF_TREACHERY)),
                    "modifiers": [tag("CannotTriggerAbilityMatching", tag("AbilityMatches", [
                        tag("AbilityOneOf", [tag("AbilityIsActionAbility"), tag("AbilityIsReactionAbility")]),
                        tag("AbilityOneOf", [tag("AbilityOnLocation", tag("Anywhere")), tag("AbilityOnEnemy", tag("AnyEnemy"))])]))]}],
    "_abilities": [{"type": action(1), "criteria": IN_MY_THREAT, "steps": [
        {"test": {"skill": skill("agility"), "difficulty": 3}}]}],
    # 失败：无头骑士（在哪都行）攻击你；检定结束（不管成败）弃掉这张——和 Haskell 版一样听检定后的消息
    # 来源是「这条能力」（Haskell 版 attrs.ability 1）；监听消息时 $source 是卡本身，这里改一下
    "_handlers": [after_test(False, [{"let": "source", "be": tag("AbilitySource", ["$source", 1])},
                                     {"query": {"kind": "enemy", "matcher": HORSEMAN_ANYWHERE}, "mode": "first", "bind": "horseman"},
                                     {"attack": {"enemy": "$horseman"}}]),
                  {"on": "SkillTestEnds", "steps": [{"let": "source", "be": tag("AbilitySource", ["$source", 1])}, discard_self()]}],
}

# 024 加速仪式：强制（你获得涌现时）：受 1 伤害或 1 恐惧。显现：已有就涌现，否则进威胁区。行动：意志 3（同被蛊惑），成功弃掉
LOGIC[24] = {
    "_onRevelation": threat_area_unless_dup(24),
    "_abilities": [
        {"type": tag("ForcedAbility", {"window": tag("GainsSurge", [tag("When"), YOU, tag("AnySource")])}), "criteria": IN_MY_THREAT,
         "steps": [{"choose": {"options": [{"label": "$label.takeDamage count=i:1.0", "steps": [damage(1)]}, {"label": "$label.takeHorror count=i:1.0", "steps": [horror(1)]}]}}]},
        {"type": action(1), "criteria": IN_MY_THREAT, "steps": break_test(24)},
    ]}

# 026 风中低语：显现：意志 3；失败差几点就随机弃几张。不管成败，你的地点「算作有毁灭」时再随机弃 1 张
DOOM_DISCARD = {"when": exists("location", doomed(YOUR_LOCATION)), "then": [random_discard(1)]}
LOGIC[26] = {"_onRevelation": [{"test": {"skill": skill("willpower"), "difficulty": 3, "revelation": True}}],
             "_handlers": [after_test(True, [DOOM_DISCARD]),
                           after_test(False, [{"repeat": {"times": "$5", "steps": [random_discard(1)]}}, DOOM_DISCARD])]}

# ---------------------------------------------------------------------- 支援
# 013 伊卡博德·克雷恩（盟友 0/3）：你 +1 意志 +1 智力。反应（你所在地点上放了毁灭之后，横置）：抽 1 张牌，或给你控制的 1 张支援放 1 充能
LOGIC[13] = {
    "health": 0, "sanity": 3,
    "_modifiers": [{"kind": "investigator", "matcher": tag("IncludeEliminated", tag("HasMatchingAsset", tag("AssetWithId", "$id"))),
                    "modifiers": [tag("SkillModifier", {"skillType": skill("willpower"), "value": 1}), tag("SkillModifier", {"skillType": skill("intellect"), "value": 1})]}],
    "_abilities": [{"type": tag("ReactionAbility", {"window": tag("PlacedDoomCounter", [tag("After"), tag("AnySource"), tag("TargetAtLocation", YOUR_LOCATION)]),
                                                    "cost": tag("ExhaustCost", tag("AssetTarget", "$id"))}),
                    "criteria": tag("ControlsThis"),
                    "steps": [{"choose": {"options": [
                        {"label": "$theLegendOfSleepyHollow.scenario.ichabodCrane.label.drawCard", "steps": [{"draw": {"amount": 1}}]},
                        {"label": "$theLegendOfSleepyHollow.scenario.ichabodCrane.label.placeCharge", "criteria": tag("AssetExists", tag("AssetControlledBy", YOU)),
                         "steps": [{"chooseFrom": {"query": {"kind": "asset", "matcher": tag("AssetControlledBy", YOU)}, "bind": "a",
                                                   "steps": [push(sub("TokenMessage", "PlaceTokens_", ["$source", tag("AssetTarget", "$a"), "Charge", 1]))]}}]}]}}]}],
}

# 014 伊卡博德的书：行动（在荒废校舍的人都能用）：弃任意张手牌，意志检定（6），每弃 1 张 +2；成功记「做了占卜」
DIVINE = {"skill": skill("willpower"), "difficulty": 6, "target": tag("AssetTarget", "$id"),
          "onSuccess": {"steps": [memory("PerformedADivinationSpell")]}}
LOGIC[14] = {"_abilities": [{"type": action(1), "criteria": tag("OnSameLocation"), "tooltip": tip("ichabodsBooks.divination"), "triggersSkillTest": True, "steps": [
    {"let": "inHand", "be": {"get": "InvestigatorHandSize", "kind": "investigator", "of": "$iid"}},
    amount("ichabodsBooks.label.cardsToDiscard", "cards", 0, "$inHand", [
        {"repeat": {"times": "$cards", "steps": [choose_discard(1)]}},
        {"if": {"gt": ["$cards", 0]},
         # 修正里的值只做变量替换、不算表达式，先 let 出来
         "then": [{"let": "bonus", "be": {"multiply": [2, "$cards"]}},
                  {"test": dict(DIVINE, modifiers=[tag("SkillModifier", {"skillType": skill("willpower"), "value": "$bonus"})])}],
         "else": [{"test": DIVINE}]}])]}]}

# 028 范布伦特的悬赏（永久）：反应（你打出费用 ≥4 的卡时，横置）：那张卡费用 −1
LOGIC[28] = {"_abilities": [{
    "type": tag("ReactionAbility", {"window": tag("PlayCard", [tag("When"), YOU, tag("BasicCardMatch", tag("CardWithCostAtLeast", 4))]),
                                    "cost": tag("ExhaustCost", tag("AssetTarget", "$id"))}),
    "criteria": tag("ControlsThis"),
    # 打出窗口 PlayCard iid CardPlay：卡在 $w1.cardPlayedCard
    "steps": [{"let": "played", "be": {"field": "cardPlayedCard", "of": "$w1"}},
              {"reduceCost": {"card": "$played", "amount": 1}}]}]}

# ---------------------------------------------------------------------- 密谋 / 场景
SWAMP = loc_is(8)
CHURCH = loc_is(10)
# 002 乘风而行：推进时不移除地点上的毁灭（keepLocationDoom）。B 面：离威利沼泽最近的、没有毁灭的、不是老荷兰教堂的地点放 1 毁灭（并列带头调查员选）；
#     骑士在场：攻击他所在地点的每个调查员；不在：从场外在沼泽生成。然后有 ≥5 个地点有毁灭 → 结局 1，否则密谋退回 A 面
UNDOOMED = tag("LocationMatchAll", [tag("LocationWithDoom", tag("EqualTo", gv(0))), tag("NotLocation", CHURCH)])
LOGIC[2] = {"_abilities": [
    # 和 Haskell 版一样：密谋推进时有一个提示用的强制能力（本身不做事，推进效果在 _onAdvance）
    {"type": tag("ForcedAbility", {"window": tag("AgendaAdvances", [tag("When"), tag("AgendaWithId", "$id")])}),
     "tooltip": tip("onTheWingsOfTheWind.doom"), "steps": []}],
    "_onAdvance": [
    {"query": {"kind": "location", "matcher": SWAMP}, "mode": "first", "bind": "swamp"},
    {"if": exists("location", tag("LocationMatchAll", [SWAMP, UNDOOMED])),
     # 和 Haskell 版一样：就算只有一个地点也让带头调查员点一下（chooseTargetM）
     "then": [{"chooseFrom": {"query": {"kind": "location", "matcher": tag("LocationMatchAll", [SWAMP, UNDOOMED])}, "bind": "l",
                              "steps": [push(sub("TokenMessage", "PlaceTokens_", ["$source", tag("LocationTarget", "$l"), "Doom", 1]))]}}],
     "else": [{"chooseFrom": {"query": {"kind": "location", "matcher": tag("NearestLocationToLocation", ["$swamp", UNDOOMED])}, "bind": "l",
                              "steps": [push(sub("TokenMessage", "PlaceTokens_", ["$source", tag("LocationTarget", "$l"), "Doom", 1]))]}}]},
    push(tag("DoStep", [1, tag("AdvanceAgendaBy", ["$id", "AgendaAdvancedWithDoom"])])),   # _onAdvance 里没有 $message，原消息照写（AdvanceAgenda 只是模式名，真消息是 AdvanceAgendaBy）
],
    "_handlers": [
        {"on": "DoStep", "global": True, "requires": [["$0", 1], [{"field": "tag", "of": "$1"}, "AdvanceAgendaBy"], [{"field": "0", "of": {"field": "contents", "of": "$1"}}, "$id"]], "steps": [
            {"query": {"kind": "enemy", "matcher": HORSEMAN}, "mode": "first", "bind": "horseman"},
            {"if": {"ne": ["$horseman", None]},
             "then": [{"forEach": {"query": {"kind": "investigator", "matcher": tag("InvestigatorAt", tag("LocationWithEnemy", HORSEMAN))}, "bind": "inv",
                                   "steps": [{"attack": {"enemy": "$horseman", "target": tag("InvestigatorTarget", "$inv")}}]}}],
             "else": [{"query": {"kind": "enemy", "matcher": tag("OutOfPlayEnemy", ["SetAsideZone", HORSEMAN])}, "mode": "first", "bind": "out"},
                      {"query": {"kind": "location", "matcher": SWAMP}, "mode": "first", "bind": "swamp"},
                      push(sub("SpawnMessage", "EnemySpawnFromOutOfPlay_", ["SetAsideZone", None, "$swamp", "$out"]))]},
            push(tag("DoStep", [2, "$1"]))]},
        {"on": "DoStep", "global": True, "requires": [["$0", 2], [{"field": "tag", "of": "$1"}, "AdvanceAgendaBy"], [{"field": "0", "of": {"field": "contents", "of": "$1"}}, "$id"]], "steps": [
            {"if": {"gte": [count("location", ANY_DOOM_L), 5]},
             "then": [push(tag("ScenarioResolution", tag("Resolution", 1)))],
             "else": [push(tag("RevertAgenda", "$id"))]}]},
    ]}

# 003 伊卡博德·克雷恩的故事：只有在荒废校舍的调查员能一起花每人 3 线索推进（advanceCost 在 gen.py）。
#     B 面：伊卡博德·克雷恩和他的书放进荒废校舍，留出的断头头颅和神秘女巫洗进遭遇牌堆
SETASIDE = lambda n: {"query": {"kind": "card", "matcher": tag("SetAsideCardMatch", tag("CardWithCardCode", cc(n)))}}
LOGIC[3] = {"_onAdvance": [
    {"query": {"kind": "location", "matcher": loc_is(9)}, "mode": "first", "bind": "school"},
    {"forEach": {"over": {"concat": [SETASIDE(13), SETASIDE(14)]}, "bind": "card", "steps": [
        {"random": {"bind": "aid"}}, push(tag("CreateAssetAt", ["$aid", "$card", tag("AtLocation", "$school")]))]}},
    {"let": "toShuffle", "be": {"concat": [SETASIDE(19), SETASIDE(25)]}},
    push(tag("ShuffleCardsIntoDeck", [tag("EncounterDeck"), "$toShuffle"])),
]}

# 004 黑森骑士：目标——轮结束时，若记住了至少每人 2 条记忆，可以推进。
#     B 面：带头调查员选一名调查员控制伊卡博德·克雷恩；骑士移到沼泽（不在场就从场外在沼泽生成）；把遭遇牌堆和弃牌堆里所有滋长的邪恶附着到骑士
MEMORIES = ["GazedIntoTheHorsemansSoul", "RecoveredTheHorsemansSkull", "LearnedTheHorsemansName", "StudiedTheHorsemansPath",
            "InterviewedVanBruntsStaff", "ReadTheHollowsHistory", "InterrogatedAnElderWitch", "ListenedToAVictimsStory", "PerformedADivinationSpell"]
LOGIC[4] = {
    "_abilities": [{"type": tag("Objective", {"abilityType": tag("ReactionAbility", {"window": tag("RoundEnds", tag("When")), "cost": tag("Free")})}),
                    "criteria": tag("RememberedAtLeast", [gv(2, True), [tag("HomebrewScenarioLogKey", "slh." + m) for m in MEMORIES]]),
                    "steps": [push(tag("AdvanceAct", ["$id", "$source", "AdvancedWithOther"]))]}],
    "_onAdvance": [
        {"query": {"kind": "asset", "matcher": tag("AssetIs", cc(13))}, "mode": "first", "bind": "ichabod"},
        {"when": {"ne": ["$ichabod", None]}, "then": [
            {"chooseFrom": {"query": {"kind": "investigator", "matcher": tag("UneliminatedInvestigator")}, "bind": "inv",
                            "lead": True, "portraits": True,
                            "questionLabel": "$theLegendOfSleepyHollow.scenario.theHessianHorseman.label.ichabod",
                            "steps": [push(tag("TakeControlOfAsset", ["$inv", "$ichabod"]))]}}]},
        {"query": {"kind": "location", "matcher": SWAMP}, "mode": "first", "bind": "swamp"},
        {"query": {"kind": "enemy", "matcher": HORSEMAN}, "mode": "first", "bind": "horseman"},
        {"if": {"ne": ["$horseman", None]},
         "then": [{"enemyMoveTo": {"enemy": "$horseman", "location": "$swamp"}}],   # 来源是本幕（Haskell 版 enemyMoveTo attrs）
         "else": [{"query": {"kind": "enemy", "matcher": tag("OutOfPlayEnemy", ["SetAsideZone", HORSEMAN])}, "mode": "first", "bind": "out"},
                  push(sub("SpawnMessage", "EnemySpawnFromOutOfPlay_", ["SetAsideZone", None, "$swamp", "$out"]))]},
        # 遭遇牌堆和弃牌堆里剩下的滋长的邪恶 = 3 − 已经附着在骑士身上的
        {"query": {"kind": "enemy", "matcher": HORSEMAN_ANYWHERE}, "mode": "first", "bind": "h"},
        {"let": "evils", "be": {"subtract": [3, {"query": {"kind": "treachery", "matcher": tag("TreacheryMatches", [tag("TreacheryIs", cc(17)), tag("TreacheryIsAttachedTo", tag("EnemyTarget", "$h"))])}, "mode": "count"}]}},
        {"repeat": {"times": "$evils", "steps": [find_encounter(tag("CardWithCardCode", cc(17)), tag("ActTarget", "$id"))]}},
    ],
    "_handlers": [{"on": "FoundEncounterCard", "steps": [
        {"query": {"kind": "enemy", "matcher": HORSEMAN_ANYWHERE}, "mode": "first", "bind": "h"}] + create_treachery_from_found(tag("AttachedToEnemy", "$h"))}],
}

# 005 驱逐幽灵：骑士 +4（每人）生命、只能被击败离场、他的强制效果失效。
#     行动（你有线索时，攻击骑士）：花 1–3 线索，用智力攻击，每花 1 点 +1 智力 +1 伤害。目标——骑士被击败后推进；B 面：结局 2
LOGIC[5] = {
    "_modifiers": [{"kind": "enemy", "matcher": HORSEMAN,
                    # 修正里的值不算表达式，先 let 出来
                    "let": [{"name": "health", "be": {"multiply": [4, PLAYERS]}}],
                    "modifiers": [tag("HealthModifier", "$health"), tag("CannotLeavePlay"), IGNORE_FORCED]}],
    "_abilities": [
        # 和 Haskell 版 fightActionWith_ #intellect 一样：能力本身标明用智力
        {"type": dict(action(1, "Fight"), skillTypes=tag("AbilitySkill", skill("intellect"))), "tooltip": tip("banishingTheSpectre.banish"), "triggersSkillTest": True,
         "criteria": criteria(tag("InvestigatorExists", tag("InvestigatorMatches", [YOU, tag("InvestigatorWithClues", tag("GreaterThanOrEqualTo", gv(1)))])),
                              tag("EnemyCriteria", tag("EnemyExists", tag("EnemyMatchAll", [HORSEMAN, tag("CanFightEnemy", tag("AbilitySource", ["$source", 1]))])))),
         "steps": [
             {"let": "most", "be": {"min": [3, {"get": "InvestigatorClues", "kind": "investigator", "of": "$iid"}]}},
             amount("banishingTheSpectre.label.cluesToSpend", "clues", 1, "$most", [
                 push(sub("InvestigatorMessage", "InvestigatorSpendClues_", ["$iid", "$clues"])),
                 {"fight": {"matcher": HORSEMAN, "skill": skill("intellect"),
                            "modifiers": [tag("SkillModifier", {"skillType": skill("intellect"), "value": "$clues"}), tag("DamageDealt", "$clues")]}}])]},
        {"type": tag("Objective", {"abilityType": tag("ForcedAbility", {"window": tag("IfEnemyDefeated", [tag("After"), tag("Anyone"), tag("ByAny"), HORSEMAN])})}),
         "limit": tag("GroupLimit", [tag("PerGame"), 1]),
         "steps": [push(tag("AdvanceAct", ["$id", "$source", "AdvancedWithOther"]))]},
    ],
    "_onAdvance": [push(tag("ScenarioResolution", tag("Resolution", 2)))],
    "advanceDeck": False,
}
