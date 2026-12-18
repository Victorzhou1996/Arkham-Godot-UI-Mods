"""幻梦之力 mod：D 梦境当费用、E 支援翻面 两组卡的规则（JSON 自定义卡语言）。logic.py 末尾把这里的 LOGIC / TEXT 并进去。
写法和 logic.py 一样：LOGIC[卡号] = meta（"def" 键并进卡面），文字用本文件的 text()。

  D 梦境当费用：14043 迷魂短笛、14054 月之视界、14055 现实断裂、14045 卢克·罗宾逊
  E 支援翻面：  14011 誓约之盟、14057 探险家的六分仪、14060 寻梦之旅、14067 乌撒之鞭、14070 阿塔尔之杖

对照的官方 Haskell 卡：
  月之视界 = 寻觅仪式 RiteOfSeeking（意志代替智力调查、DiscoveredClues 1）+ 手电筒 Flashlight（本次检定地点隐藏值 -2）
  现实断裂 = 枯萎术 Shriveling 一类（意志攻击、DamageDealt 1）+ 简易武器 ImprovisedWeapon（受攻击敌人本次 EnemyFight -1）
  卢克 = 灵能匕首 SpiritAthame1 / 接地 Grounded1（[[法术]]来源的检定期间的快速能力，AnySkillValue）
  誓约之盟 = 附属事件（place AttachedToAsset）+ 不稳定结界 UnstableWarding（「支援将被击败时」AssetDefeated #when）
  寻梦之旅 = 简易武器（playableFromDiscard、$playedFrom）
"""
from common import *

LOGIC = {}
TEXT = {}
def text(key, zh, en):
    TEXT[key] = {"zh": zh, "en": en}
    return "$mod.pod." + key

def opt(key, steps, cond=None):
    """choose 的一个选项。条件写在 "criteria"（runChoose 的 optionApplies 只读这个键；common.option 写的 "if" 不会被读）"""
    o = {"label": label(key), "steps": steps}
    if cond is not None:
        o["criteria"] = cond
    return o
def choose_or_skip(options, done_key):
    """「你可以……」：选项之外加一个「不」（runChoose 的 done）"""
    return {"choose": {"options": options, "done": label(done_key)}}
def q(kind, m): return {"kind": kind, "matcher": m}

CAN_FIGHT = exists("enemy", tag("CanFightEnemy", SELF_SOURCE))
SELF_READY = tag("AssetMatches", [SELF, tag("AssetReady")])
HAS_DREAMING = exists("asset", DREAMING_YOURS)
# 步骤里的 You 是当前行动的调查员，步骤里一律用 ME（$iid）；criteria 里用 YOU
MY_DREAMING = dreaming_of(ME)
MY_LOCATION = tag("LocationWithInvestigator", ME)
def discard_this(): return push(tag("Discard", ["$iid", "$source", tag("AssetTarget", "$id")]))
def this_test_of_this_ability():
    """「本次检定」：本能力（$source = 这条能力）发起的下一次检定，检定结束就失效。
    检定开始前先建好效果，和 Haskell 卡先 skillTestModifier sid 再 investigate 同一个意思（JSON 的检定步骤自己取 sid，拿不到）"""
    return tag("EffectSkillTestMatchingWindow", tag("SkillTestSourceMatches", tag("SourceIs", "$source")))
def willpower_skills(): return tag("AbilitySkill", skill("willpower"))
def place_dream_on_yours():
    return choose_from("asset", MY_DREAMING, "d", [place_dream("$d")], label_key="placeDreamOn")

def dream_or_pay(token, pay_key, pay_steps):
    """「如果本次技能检定期间揭示了[token]，你必须在你控制的一张入梦中的卡牌上放置1资源（从供应堆拿取）作为梦境标记，或者……并弃掉本卡牌」"""
    return {"tokens": tag("ChaosTokenFaceIs", token), "steps": [
        {"choose": {"options": [
            opt("dreamRiderPlace", [place_dream_on_yours()], cond=q("asset", MY_DREAMING)),
            opt(pay_key, pay_steps + [discard_this()]),
        ]}}]}
text("labels.dreamRiderPlace", "在你控制的一张入梦中的卡牌上放置1资源（从供应堆拿取）作为梦境标记",
     "Place 1 resource (from the token pool) on a dreaming card you control, as a dream")


# ---------------------------------------------------------------- D 梦境当费用

# 14043 迷魂短笛：使用(3充能)。[action]横置迷魂短笛，并花费1充能，或在你控制的一张入梦中的卡牌上放置1资源（从供应堆拿取）作为梦境标记：
#   谈判。治愈你所在地点一位调查员控制的一张卡牌上的1点恐惧。该卡牌的控制者可以抽取1张卡牌。
#   两种付法写成两条能力；「放梦境」那条在步骤开头先放（criteria 保证你控制入梦中的卡牌）。
def fife_inv(loc): return tag("HealableInvestigator", [SELF_SOURCE, "HorrorType", tag("InvestigatorAt", loc)])
def fife_asset(loc): return tag("HealableAsset", [SELF_SOURCE, "HorrorType", tag("AssetControlledBy", tag("InvestigatorAt", loc))])
FIFE_TARGET_EXISTS = tag("AnyCriterion", [exists("investigator", fife_inv(YOUR_LOCATION)), exists("asset", fife_asset(YOUR_LOCATION))])
FIFE_INV, FIFE_ASSET = fife_inv(MY_LOCATION), fife_asset(MY_LOCATION)
def fife_may_draw(who):
    # 由「该卡牌的控制者」决定抽不抽：把 $iid 换成他，choose 和 draw 都看 $iid
    return [{"let": "iid", "be": who},
            choose_or_skip([opt("fifeDraw", [{"draw": {"amount": 1}}])], "fifeNoDraw")]
FIFE_HEAL = {"choose": {"options": [
    {"label": label("fifeHealInvestigator"), "query": q("investigator", FIFE_INV), "bind": "who",
     "steps": [heal_horror(tag("InvestigatorTarget", "$who"), 1)] + fife_may_draw("$who")},
    {"label": label("fifeHealAsset"), "query": q("asset", FIFE_ASSET), "bind": "a",
     "steps": [{"let": "who", "be": {"get": "AssetController", "kind": "asset", "of": "$a"}},
               heal_horror(tag("AssetTarget", "$a"), 1)] + fife_may_draw("$who")},
]}}
LOGIC["14043"] = {"_abilities": [
    {"type": action(1, "Parley", cost=[exhaust_cost(), use_cost("Charge", 1)]),
     "criteria": criteria(CONTROLS_THIS, FIFE_TARGET_EXISTS),
     "tooltip": text("tooltips.fifeCharge", "横置迷魂短笛，并花费1充能：谈判。治愈你所在地点一位调查员控制的一张卡牌上的1点恐惧，该卡牌的控制者可以抽取1张卡牌",
                     "Exhaust Enchanting Fife and spend 1 charge: Parley. Heal 1 horror from a card controlled by an investigator at your location; that card's controller may draw a card"),
     "steps": [FIFE_HEAL]},
    {"type": action(1, "Parley", cost=[exhaust_cost()]),
     "criteria": criteria(CONTROLS_THIS, HAS_DREAMING, FIFE_TARGET_EXISTS),
     "tooltip": text("tooltips.fifeDream", "横置迷魂短笛，并在你控制的一张入梦中的卡牌上放置1资源（从供应堆拿取）作为梦境标记：谈判。治愈你所在地点一位调查员控制的一张卡牌上的1点恐惧，该卡牌的控制者可以抽取1张卡牌",
                     "Exhaust Enchanting Fife and place 1 resource (from the token pool) on a dreaming card you control, as a dream: Parley. Heal 1 horror from a card controlled by an investigator at your location; that card's controller may draw a card"),
     "steps": [place_dream_on_yours(), FIFE_HEAL]},
]}
text("labels.fifeHealInvestigator", "治愈该调查员的1点恐惧", "Heal 1 horror from that investigator")
text("labels.fifeHealAsset", "治愈该支援上的1点恐惧", "Heal 1 horror from that asset")
text("labels.fifeDraw", "抽取1张卡牌", "Draw a card")
text("labels.fifeNoDraw", "不抽牌", "Do not draw")

# 14054 月之视界：梦境3。使用(4充能)。[action]：调查([willpower])。发动时可以花费1充能：本次检定你所在地点隐藏值-2，
#   成功则发现你所在地点额外1个线索。揭示[skull]：在你控制的一张入梦中的卡牌上放置1个梦境标记，或者受到1点恐惧并弃掉本卡牌。
#   「可以花费1充能」写成两条能力（不花 / 花）。
LUNAR_SKULL = dream_or_pay("Skull", "lunarHorrorDiscard", [take_damage(0, 1)])
def lunar_investigate(extra_mods):
    return {"investigate": {"skill": skill("willpower"), "insteadOf": skill("intellect"), "modifiers": extra_mods,
                            "onReveal": LUNAR_SKULL}}
LOGIC["14054"] = {"_abilities": [
    {"type": dict(action(1, "Investigate"), skillTypes=willpower_skills()), "criteria": CONTROLS_THIS, "triggersSkillTest": True,
     "tooltip": text("tooltips.lunarSight", "调查([willpower])。揭示[skull]：在你控制的一张入梦中的卡牌上放置1个梦境标记，或者受到1点恐惧并弃掉本卡牌",
                     "Investigate ([willpower]). If a [skull] is revealed: place 1 dream on a dreaming card you control, or take 1 horror and discard this card"),
     "steps": [lunar_investigate([])]},
    {"type": dict(action(1, "Investigate", cost=use_cost("Charge", 1)), skillTypes=willpower_skills()), "criteria": CONTROLS_THIS,
     "triggersSkillTest": True,
     "tooltip": text("tooltips.lunarSightCharge", "花费1充能：调查([willpower])，本次检定你所在地点隐藏值-2，成功则发现你所在地点额外1个线索。揭示[skull]：在你控制的一张入梦中的卡牌上放置1个梦境标记，或者受到1点恐惧并弃掉本卡牌",
                     "Spend 1 charge: Investigate ([willpower]); your location gets -2 shroud for this test, and if you succeed discover 1 additional clue there. If a [skull] is revealed: place 1 dream on a dreaming card you control, or take 1 horror and discard this card"),
     "steps": [
         {"withLocationOf": {"of": "$iid", "steps": [
             {"modify": {"target": tag("LocationTarget", "$location"), "modifiers": [tag("ShroudModifier", -2)],
                         "window": this_test_of_this_ability()}}]}},
         lunar_investigate([tag("DiscoveredClues", 1)])]},
]}
text("labels.lunarHorrorDiscard", "受到1点恐惧并弃掉本卡牌", "Take 1 horror and discard this card")

# 14055 现实断裂：梦境3。使用(4充能)。[action]：攻击([willpower])。发动时可以花费1充能：受到攻击的敌人本次检定攻击值-2，
#   成功则伤害+1。揭示[cultist]：在你控制的一张入梦中的卡牌上放置1个梦境标记，或者受到1点伤害并弃掉本卡牌。
#   花充能那条先选敌人（-2 要给那个敌人），再对它攻击（同 logic.py 的 14040）。
FRACTURE_CULTIST = dream_or_pay("Cultist", "fractureDamageDiscard", [take_damage(1, 0)])
LOGIC["14055"] = {"_abilities": [
    {"type": dict(action(1, "Fight"), skillTypes=willpower_skills()), "criteria": criteria(CONTROLS_THIS, CAN_FIGHT), "triggersSkillTest": True,
     "tooltip": text("tooltips.realityFracture", "攻击([willpower])。揭示[cultist]：在你控制的一张入梦中的卡牌上放置1个梦境标记，或者受到1点伤害并弃掉本卡牌",
                     "Fight ([willpower]). If a [cultist] is revealed: place 1 dream on a dreaming card you control, or take 1 damage and discard this card"),
     "steps": [{"fight": {"skill": skill("willpower"), "onReveal": FRACTURE_CULTIST}}]},
    {"type": dict(action(1, "Fight", cost=use_cost("Charge", 1)), skillTypes=willpower_skills()), "criteria": criteria(CONTROLS_THIS, CAN_FIGHT),
     "triggersSkillTest": True,
     "tooltip": text("tooltips.realityFractureCharge", "花费1充能：攻击([willpower])，受到攻击的敌人本次检定攻击值-2，成功则伤害+1。揭示[cultist]：在你控制的一张入梦中的卡牌上放置1个梦境标记，或者受到1点伤害并弃掉本卡牌",
                     "Spend 1 charge: Fight ([willpower]); the attacked enemy gets -2 fight for this test, and +1 damage if you succeed. If a [cultist] is revealed: place 1 dream on a dreaming card you control, or take 1 damage and discard this card"),
     "steps": [choose_from("enemy", tag("CanFightEnemy", SELF_SOURCE), "e", [
         {"modify": {"target": tag("EnemyTarget", "$e"), "modifiers": [tag("EnemyFight", -2)], "window": this_test_of_this_ability()}},
         {"fight": {"matcher": tag("EnemyWithId", "$e"), "skill": skill("willpower"), "modifiers": [damage_dealt(1)],
                    "onReveal": FRACTURE_CULTIST}}])]},
]}
text("labels.fractureDamageDiscard", "受到1点伤害并弃掉本卡牌", "Take 1 damage and discard this card")

# 14045 卢克·罗宾逊：梦境3。盟友 1/1。
#   强制 - 入场时：治愈1点伤害，获得1资源，并补充你控制的一个支援的1充能。
#   [fast] 在[[法术]]卡牌上的技能检定期间，将卢克翻至背面朝上，并将你的2资源放在他上面作为梦境标记：你本次检定+2技能值。（每轮最多一次。）
#   「你的2资源」写成费用 ResourceCost 2（付不起就不给），翻面时从供应堆放 2 梦境，数目一样。
CHARGE_ASSETS = tag("AssetMatches", [tag("AssetControlledBy", ME), tag("AssetWithUseType", "Charge"), tag("AssetNotAtUseLimit")])
LOGIC["14045"] = {"_abilities": [
    {"type": forced(tag("AssetEntersPlay", [AFTER, SELF])), "criteria": CONTROLS_THIS,
     "tooltip": text("tooltips.lukeEnters", "卢克·罗宾逊入场：治愈1点伤害，获得1资源，并补充你控制的一个支援的1充能",
                     "Luke Robinson enters play: heal 1 damage, gain 1 resource, and replenish 1 charge on an asset you control"),
     "steps": [
         {"when": q("investigator", tag("HealableInvestigator", ["$source", "DamageType", ME])),
          "then": [heal_damage(tag("InvestigatorTarget", "$iid"), 1)]},
         gain_resources(1),
         choose_from("asset", CHARGE_ASSETS, "c", [push(tag("AddUses", ["$source", "$c", "Charge", 1]))], label_key="lukeCharge")]},
    {"type": fast(resource_cost(2)), "limit": per_round(),
     "criteria": criteria(CONTROLS_THIS, tag("DuringSkillTest", tag("YourSkillTest", tag("SkillTestSourceMatches", tag("SourceWithTrait", "Spell"))))),
     "tooltip": text("tooltips.lukeBoost", "在[[法术]]卡牌上的技能检定期间，将卢克·罗宾逊翻至背面朝上，并将你的2资源放在他上面作为梦境标记：你本次检定得到+2技能值（每轮最多一次）",
                     "During a skill test on a [[Spell]] card, flip Luke Robinson facedown and place 2 of your resources on him, as dreams: you get +2 skill value for this test (max once per round)"),
     "steps": [
         {"withSkillTest": {"steps": [{"modify": {"target": tag("InvestigatorTarget", "$iid"), "modifiers": [any_skill(2)],
                                                  "window": tag("EffectSkillTestWindow", "$skillTestId")}}]}},
         flip_facedown("$id", 2)]},
]}
text("labels.lukeCharge", "选择要补充1充能的支援", "Choose an asset to replenish 1 charge on")


# ---------------------------------------------------------------- E 支援翻面

# 14011 誓约之盟：升级事件，0 费。附属到你所在地点一位调查员控制的[[盟友]]支援上。所附属的支援得到+1生命值和+1神智值。
#   [reaction] 所附属的支援将要被击败时：改为弃掉誓约之盟。将所附属的支援翻至背面朝上，并在其上放置1个梦境标记。
#   「改为」：在 AssetDefeated #when 窗口里把支援翻面（RemoveFromPlay），队列里后面的 Do AssetDefeated 找不到支援就什么也不做。
def allies_at(loc): return tag("AssetMatches", [tag("AssetWithTrait", "Ally"), tag("AssetControlledBy", tag("InvestigatorAt", loc))])
ALLY_HERE = allies_at(YOUR_LOCATION)
OATH_HOST = tag("AssetWithAttachedEvent", tag("EventWithId", "$id"))
LOGIC["14011"] = {
    "def": {"criteria": exists("asset", ALLY_HERE)},
    "_onPlay": [choose_from("asset", allies_at(MY_LOCATION), "a",
                            [{"place": {"target": tag("EventTarget", "$id"), "placement": tag("AttachedToAsset", ["$a", None])}}],
                            label_key="oathswornAttach")],
    "_modifiers": [{"kind": "asset", "matcher": OATH_HOST, "modifiers": [tag("HealthModifier", 1), tag("SanityModifier", 1)]}],
    "_abilities": [
        {"type": reaction(tag("AssetDefeated", [WHEN, tag("ByAny"), OATH_HOST])), "criteria": CONTROLS_THIS,
         "tooltip": text("tooltips.oathswornSave", "所附属的支援将要被击败时：改为弃掉誓约之盟。将所附属的支援翻至背面朝上，并在其上放置1个梦境标记",
                         "When attached asset would be defeated: discard Oathsworn instead. Flip attached asset facedown and place 1 dream on it"),
         "steps": [first("asset", OATH_HOST, "host"),
                   push(tag("Discard", ["$iid", "$source", tag("EventTarget", "$id")])),
                   {"when": {"ne": ["$host", None]}, "then": [flip_facedown("$host", 1)]}]},
    ],
}
text("labels.oathswornAttach", "选择誓约之盟要附属的盟友支援", "Choose an Ally asset to attach Oathsworn to")

# 14057 探险家的六分仪：梦境2。[action]：调查([intellect])，+1[intellect]。失败：将你控制的一个非弱点、非剧情支援翻至背面朝上并放3个梦境标记；
#   成功：可以横置六分仪，发现你所在地点额外1个线索。
LOGIC["14057"] = {"_abilities": [
    {"type": action(1, "Investigate"), "criteria": CONTROLS_THIS, "triggersSkillTest": True,
     "tooltip": text("tooltips.sextant", "调查，+1[intellect]。失败：将你控制的一个非弱点、非剧情支援翻至背面朝上并放置3个梦境标记；成功：可以横置探险家的六分仪，发现你所在地点额外1个线索",
                     "Investigate, +1 [intellect]. If you fail, flip a non-weakness, non-story asset you control facedown with 3 dreams; if you succeed, you may exhaust Explorer's Sextant to discover 1 additional clue at your location"),
     "steps": [{"investigate": {
         "modifiers": [skill_mod("intellect", 1)],
         "onFailure": {"steps": [flip_one_of_yours(3)]},
         "onSuccess": {"steps": [choose_or_skip([opt("sextantClue", [exhaust(tag("AssetTarget", "$id")), {"discover": {"amount": 1}}],
                                                     cond=q("asset", SELF_READY))], "sextantNo")]}}}]},
]}
text("labels.sextantClue", "横置探险家的六分仪，发现你所在地点额外1个线索", "Exhaust Explorer's Sextant to discover 1 additional clue at your location")
text("labels.sextantNo", "不横置", "Do not")

# 14060 寻梦之旅：事件，1 费。可以从弃牌堆打出，额外费用：将你控制的一个非弱点、非剧情支援翻至背面朝上并放2个梦境标记；这么做的话结算后放到牌库底。
#   调查([intellect])，+2[intellect]；成功可以抽取1张卡牌。
#   真的「从弃牌堆打出」：卡面 playableFromDiscard（同简易武器）；能不能打看 def 的 criteria（在弃牌堆就要有能翻的支援）。
#   额外费用在打出结算的第一步付（$playedFrom 是 FromDiscard 时）；结算完：_modifiers 让它不进弃牌堆（SetAfterPlay RemoveThisFromGame），
#   _handlers 在 FinishedEvent 时把这张牌放到拥有者牌库底。
FROM_DISCARD = tag("FromDiscard")
LOGIC["14060"] = {
    "def": {"playableFromDiscard": True, "actions": ["Investigate"],
            "criteria": tag("AnyCriterion", [tag("Negate", tag("InYourDiscard")), exists("asset", FLIPPABLE_YOURS)])},
    "_onPlay": [
        {"when": {"eq": ["$playedFrom", FROM_DISCARD]}, "then": [flip_one_of_yours(2)]},
        {"investigate": {"modifiers": [skill_mod("intellect", 2)],
                         "onSuccess": {"steps": [choose_or_skip([opt("dreamQuestDraw", [{"draw": {"amount": 1}}])], "dreamQuestNoDraw")]}}},
    ],
    "_modifiers": [{"kind": "event", "matcher": tag("EventWithId", "$id"), "requires": [["$playedFrom", FROM_DISCARD]],
                    "modifiers": [tag("SetAfterPlay", tag("RemoveThisFromGame"))]}],
    "_handlers": [{"on": "FinishedEvent", "global": True, "requires": [["$0", "$id"], ["$playedFrom", FROM_DISCARD]],
                   "steps": [{"let": "card", "be": {"apply": "fetchCard", "kind": "event", "to": "$id"}},
                             push(tag("PutCardOnBottomOfDeck", ["$owner", tag("InvestigatorDeck", "$owner"), "$card"]))]}],
}
text("labels.dreamQuestDraw", "抽取1张卡牌", "Draw 1 card")
text("labels.dreamQuestNoDraw", "不抽牌", "Do not draw")

# 14067 乌撒之鞭：梦境2。[action]：攻击([combat])，+2[combat]。失败：将你控制的一个非弱点、非剧情支援翻至背面朝上并放2个梦境标记；
#   成功且受到攻击的敌人为非[[精英]]：可以横置乌撒之鞭，自动躲避该敌人。先选敌人再攻击（同 14040），精英与否选的时候就知道。
def lash_fight(on_success):
    f = {"matcher": tag("EnemyWithId", "$e"), "modifiers": [skill_mod("combat", 2)], "onFailure": {"steps": [flip_one_of_yours(2)]}}
    if on_success:
        f["onSuccess"] = {"steps": on_success}
    return {"fight": f}
LASH_EVADE = choose_or_skip([opt("lashEvade", [exhaust(tag("AssetTarget", "$id")),
                                               push(sub("EvadeMessage", "EvadedTarget_", ["$iid", tag("EnemyTarget", "$e")]))],
                                 cond=q("asset", SELF_READY))], "lashNoEvade")
LOGIC["14067"] = {"_abilities": [
    {"type": action(1, "Fight"), "criteria": criteria(CONTROLS_THIS, CAN_FIGHT), "triggersSkillTest": True,
     "tooltip": text("tooltips.lash", "攻击，+2[combat]。失败：将你控制的一个非弱点、非剧情支援翻至背面朝上并放置2个梦境标记；成功且敌人为非精英：可以横置乌撒之鞭，自动躲避该敌人",
                     "Fight, +2 [combat]. If you fail, flip a non-weakness, non-story asset you control facedown with 2 dreams; if you succeed and the enemy is non-Elite, you may exhaust Lash of Ulthar to automatically evade it"),
     "steps": [choose_from("enemy", tag("CanFightEnemy", SELF_SOURCE), "e", [
         {"if": q("enemy", tag("EnemyMatchAll", [tag("EnemyWithId", "$e"), tag("EnemyWithoutTrait", "Elite")])),
          "then": [lash_fight([LASH_EVADE])], "else": [lash_fight(None)]}])]},
]}
text("labels.lashEvade", "横置乌撒之鞭，自动躲避该敌人", "Exhaust Lash of Ulthar to automatically evade that enemy")
text("labels.lashNoEvade", "不躲避", "Do not")

# 14070 阿塔尔之杖：你可以额外控制1张入梦中的卡牌。
#   [reaction] 你控制的一个支援被翻至背面朝上后，横置阿塔尔之杖：发现你所在地点的1个线索，并将你控制的一张入梦中的卡牌上的1个梦境标记移动到你的资源池，作为资源。
#   梦境移出：伯克鲁格神像也算（「如同其是你控制的一张入梦中的卡牌」），所以用 DREAM_HOLDERS_YOURS。
STAFF_DREAMS = with_dreams(DREAM_HOLDERS_YOURS)
STAFF_DREAMS_ME = with_dreams(dream_holders_of(ME))
LOGIC["14070"] = {
    "_modifiers": [{"kind": "investigator", "matcher": tag("InvestigatorWithId", "$controller"),
                    "modifiers": [tag("ScenarioModifier", "dreamingLimit+1")]}],
    "_abilities": [
        {"type": reaction(tag("ScenarioEvent", [AFTER, YOU, "assetFlippedFacedown"]), exhaust_cost()),
         "criteria": criteria(CONTROLS_THIS, tag("AnyCriterion", [tag("ClueOnLocation"), exists("asset", STAFF_DREAMS)])),
         "tooltip": text("tooltips.staff", "你控制的支援被翻至背面朝上后，横置阿塔尔之杖：发现你所在地点的1个线索，并将你控制的一张入梦中的卡牌上的1个梦境标记移动到你的资源池，作为资源",
                         "After an asset you control is flipped facedown, exhaust Staff of Atal: discover 1 clue at your location and move 1 dream from a dreaming card you control to your resource pool, as a resource"),
         "steps": [{"discover": {"amount": 1}},
                   choose_from("asset", STAFF_DREAMS_ME, "d", [{"moveDream": {"from": "$d", "toResources": "$iid", "amount": 1}}],
                               label_key="moveDreamFrom")]},
    ],
}

# ---------------------------------------------------------------- 实测（2026-12-16，核心 dream1216a，tests/batch_de.py 73 项全过）还剩的问题
# 1. 【要核心改】卢克的快速能力在默认设置（检定中忽略无关触发 ignoreUnrelatedSkillTestTriggers = 开）下不出现：
#    JSON 能力的 abilityWantsSkillTest 一直是 Nothing（Custom/Ability.hs applySpec 没像 Ability.withCriteria 那样
#    从 criteria 里的 DuringSkillTest 推出来），Investigator/Runner.runWindow 就把它当无关快速能力藏掉。
#    关掉这个设置后实测正常（+2、付 2 资源、翻面 2 梦境）。建议核心 applySpec 里补
#    abilityWantsSkillTest = wantsSkillTestFromCriteria <decoded criteria>（或 spec 加 "wantsSkillTest" 键）。
# 2. onSuccess / onFailure / onReveal 的步骤在检定开始时就算好（capture）：失败时能翻哪些支援、有没有入梦中的卡牌、
#    六分仪/鞭子是否横置，都按检定开始时的局面。实测正常；检定中途场面变化的极端情况没覆盖。
# 3. 「可以花费1充能」、迷魂短笛两种付法都是两条能力（两个按钮）；迷魂短笛「放梦境」在步骤第一步放，不是真费用。
# 4. 誓约之盟的「改为」：在 AssetDefeated #when 窗口里翻面，后面的 Do AssetDefeated 落空（实测盟友没进弃牌堆、翻成 1 梦境入梦中的卡牌），
#    但「支援被击败后」#after 窗口仍会开。要彻底干净需核心加 cancelAssetDefeat 步骤（同 UnstableWarding.cancelPendingDefeat）。
# 5. 翻面（flipFacedown）不检查入梦上限：阿塔尔之杖实测时已有 4 张入梦中的卡牌，再翻一张变 5 张。规则上翻面是否受上限约束待定。
# 6. 卢克「每轮最多一次」挂在实体上，翻面再翻回是新实体，限制可能重置；「补充1充能」= AddUses 1（不超过使用上限），
#    「治愈1点伤害」按治愈你自己。
# 7. 寻梦之旅：def 写了 "actions": ["Investigate"]；从弃牌堆打出的额外费用在结算第一步付；放牌库底用
#    SetAfterPlay RemoveThisFromGame + global FinishedEvent 处理器 PutCardOnBottomOfDeck（实测在牌库底、不在弃牌堆）。
# 8. 步骤里的查询一律用 ME（$iid）；criteria 里用 YOU。
