"""幻梦之力 mod：B 组（移除梦境）、C 组（移动梦境标记）的卡。logic.py 末尾会把这里的 LOGIC / TEXT 并进去。
注意：步骤里的 You 是「当前行动的调查员」（Game.hs activeInvestigatorIdL），不一定是用能力的人；
所以步骤里的查询一律写 ME（$iid），criteria 里的 You 引擎会换成用能力的人，照常写 YOU。"""
from common import *

LOGIC = {}
TEXT = {}
def text(key, zh, en):
    TEXT[key] = {"zh": zh, "en": en}
    return "$mod.pod." + key

IDOL_LIMIT = 5                                        # 伯克鲁格神像上最多 5 梦境

def holders_from(who):
    """可以移走梦境的：有梦境的入梦中的卡牌或伯克鲁格神像"""
    return with_dreams(tag("AssetMatches", [tag("AssetOneOf", [tag("AssetIs", DREAMING_CARD), tag("AssetIs", IDOL)]),
                                            tag("AssetControlledBy", who)]))
def holders_to(who, exclude=None):
    """可以移入梦境标记的：入梦中的卡牌，或梦境不到 5 的伯克鲁格神像；exclude 是移出的那张"""
    ms = [tag("AssetOneOf", [tag("AssetIs", DREAMING_CARD),
                             tag("AssetMatches", [tag("AssetIs", IDOL),
                                                  tag("AssetWithTokens", [tag("LessThan", gv(IDOL_LIMIT)), DREAM])])]),
          tag("AssetControlledBy", who)]
    if exclude:
        ms.append(tag("NotAsset", tag("AssetWithId", exclude)))
    return tag("AssetMatches", ms)
def can_move(who=YOU):
    """criteria：有一对不同的「移出 / 移入」对象"""
    return tag("DifferentAssetsExist", [holders_from(who), holders_to(who)])
def move_between(who=ME, optional=False):
    """common.move_dream_between_yours（步骤里用 ME，神像满 5 不能移入）；optional 加「不移动」"""
    spec = move_dream_between_yours(who=who)
    if optional:
        spec["chooseFrom"]["optional"] = True
        spec["chooseFrom"]["declineLabel"] = label("dreamDecline")
    return spec
text("labels.dreamDecline", "不移动", "Do not move")

HAS_DREAMING = exists("asset", with_dreams(DREAMING_YOURS))   # criteria：你控制的入梦中的卡牌上有梦境

# ---------------------------------------------------------------- B 移除梦境

# 14002 塞勒菲斯骑士：梦境4。你所在地点其他调查员的伤害/恐惧可分配给它（同 Brother Xavier (1)）。
#   [reaction] 被击败时：移除你控制的一张入梦中的卡牌上的1个梦境标记
LOGIC["14002"] = {
    "_modifiers": [{"kind": "investigator",
                    "matcher": tag("InvestigatorMatches", [tag("NotInvestigator", tag("InvestigatorWithId", "$controller")),
                                                           tag("InvestigatorAt", tag("LocationWithAsset", SELF))]),
                    "modifiers": [tag("CanAssignDamageToAsset", "$id"), tag("CanAssignHorrorToAsset", "$id")]}],
    "_abilities": [
        {"type": reaction(tag("AssetDefeated", [WHEN, tag("ByAny"), SELF])), "criteria": criteria(CONTROLS_THIS, HAS_DREAMING),
         "tooltip": text("tooltips.knightDefeated", "塞勒菲斯骑士被击败时：移除你控制的一张入梦中的卡牌上的1个梦境标记",
                         "Knight of Celephaïs is defeated: remove 1 dream from a dreaming card you control"),
         "steps": [remove_dream_from_yours(ME)]},
    ],
}

# 14003 骑士长剑：梦境3。[action] 攻击，伤害+1；本次攻击击败敌人时可横置它，移除你控制的一张入梦中的卡牌上的1个梦境标记
#   第二条：IfEnemyDefeated #after You (BySource (SourceIsAbility 能力1))，费用横置（实测：窗口是 IfEnemyDefeated）
# 击败来源是 UseAbilitySource iid (AssetSource id) 1，SourceIs (AbilitySource …) 比不上；SourceIsAbility 两种都认
LONGSWORD_FIGHT = tag("AbilityIs", [SELF_SOURCE, 1])
LOGIC["14003"] = {"_abilities": [
    {"type": action(1, "Fight"), "criteria": criteria(CONTROLS_THIS, exists("enemy", tag("CanFightEnemy", SELF_SOURCE))),
     "triggersSkillTest": True,
     "tooltip": text("tooltips.longswordFight", "攻击（[combat]），本次攻击造成伤害+1", "Fight ([combat]). This attack deals +1 damage"),
     "steps": [{"fight": {"modifiers": [damage_dealt(1)]}}]},
    {"type": reaction(tag("IfEnemyDefeated", [AFTER, YOU, tag("BySource", tag("SourceIsAbility", LONGSWORD_FIGHT)), tag("AnyEnemy")]),
                      cost=exhaust_cost()),
     "criteria": criteria(CONTROLS_THIS, HAS_DREAMING),
     "tooltip": text("tooltips.longswordDefeat", "本次攻击击败了敌人：横置骑士长剑，移除你控制的一张入梦中的卡牌上的1个梦境标记",
                     "This attack defeated an enemy: exhaust Knight's Longsword to remove 1 dream from a dreaming card you control"),
     "steps": [remove_dream_from_yours(ME)]},
]}

# 14008 掌控梦境（技能）：检定成功时，移除你所在地点一位调查员控制的一张入梦中的卡牌上的1个梦境标记。
#   投入的技能卡在成功时收到 PassedSkillTest，目标是它自己（同 Overpower：PassedSkillTest _ _ _ (isTarget attrs)）。
#   「你」= 投入它的人（技能卡的 owner），不一定是检定的人。
MASTERY_DREAMING = dreaming_of(tag("InvestigatorAt", tag("LocationWithInvestigator", ME)))
LOGIC["14008"] = {"_handlers": [
    {"on": "PassedSkillTest", "requires": [["$3", tag("SkillTarget", "$id")]],
     "steps": [{"let": "iid", "be": "$owner"},
               choose_from("asset", with_dreams(MASTERY_DREAMING), "d", [remove_dream("$d")], label_key="removeDreamFrom")]},
]}

# ---------------------------------------------------------------- C 移动梦境标记

# 14016 万世魔典：梦境2。使用(3秘密)。
#   [reaction] 入场后：将你控制的一张入梦中的卡牌上的1个梦境标记移到你控制的另一张入梦中的卡牌上。
#   [fast] 你的回合，花1秘密并横置：选择你所在地点的一位调查员，其抽1张牌
CAN_DRAW_HERE = tag("InvestigatorMatches", [tag("InvestigatorAt", YOUR_LOCATION), tag("InvestigatorWithoutModifier", tag("CannotDrawCards"))])
LOGIC["14016"] = {"_abilities": [
    {"type": reaction(tag("AssetEntersPlay", [AFTER, SELF])), "criteria": criteria(CONTROLS_THIS, can_move()),
     "tooltip": text("tooltips.grimoireEnter", "万世魔典入场后：将你控制的一张入梦中的卡牌上的1个梦境标记移动到你控制的另一张入梦中的卡牌上",
                     "After Grimoire of Ages enters play: move 1 dream from a dreaming card you control to another dreaming card you control"),
     "steps": [move_between()]},
    {"type": fast(costs(use_cost("Secret", 1), exhaust_cost())),
     "criteria": criteria(CONTROLS_THIS, tag("DuringTurn", YOU), exists("investigator", CAN_DRAW_HERE)),
     "tooltip": text("tooltips.grimoireDraw", "花费1秘密并横置万世魔典：选择你所在地点的一位调查员，其抽取1张卡牌",
                     "Spend 1 secret and exhaust Grimoire of Ages: choose an investigator at your location to draw 1 card"),
     "steps": [choose_from("investigator",
                           tag("InvestigatorMatches", [tag("InvestigatorAt", tag("LocationWithInvestigator", ME)),
                                                       tag("InvestigatorWithoutModifier", tag("CannotDrawCards"))]),
                           "who", [{"draw": {"iid": "$who", "amount": 1}}], label_key="grimoireDrawWho")]},
]}
text("labels.grimoireDrawWho", "选择你所在地点的一位调查员抽取1张卡牌", "Choose an investigator at your location to draw 1 card")

# 14017 月面图：梦境3。使用(3秘密)。[action] 花1秘密：调查（[intellect]），+2[intellect]；成功可以在你的入梦中的卡牌之间移动1个梦境标记
LOGIC["14017"] = {"_abilities": [
    {"type": action(1, "Investigate", cost=use_cost("Secret", 1)), "criteria": CONTROLS_THIS, "triggersSkillTest": True,
     "tooltip": text("tooltips.lunarInvestigate", "花费1秘密：调查（[intellect]），+2[intellect]；成功可以在你的入梦中的卡牌之间移动1个梦境标记",
                     "Spend 1 secret: Investigate ([intellect]), +2 [intellect]; if you succeed you may move 1 dream between your dreaming cards"),
     "steps": [{"investigate": {"modifiers": [skill_mod("intellect", 2)],
                                "onSuccess": {"steps": [when(can_move(), [move_between(optional=True)])]}}}]},
]}

# 14028 伯克鲁格神像（伊布遗物）：梦境可以移入、移出它，如同入梦中的卡牌（common.DREAM_HOLDERS_YOURS / 上面的 holders_*）。
#   强制 - 你的回合开始后：将你控制的一张入梦中的卡牌上的1个梦境标记移到神像上（神像上最多5个梦境标记）。
#   [action]：把神像上的所有梦境标记移到你控制的一个具有使用(秘密)的支援上，作为秘密
SECRET_ASSET_YOURS = tag("AssetMatches", [tag("AssetControlledBy", YOU), tag("AssetWithUseType", "Secret")])
LOGIC["14028"] = {"_abilities": [
    {"type": forced(tag("TurnBegins", [AFTER, YOU])),
     "criteria": criteria(CONTROLS_THIS, tag("TokensOnThis", [DREAM, tag("LessThan", gv(IDOL_LIMIT))]), HAS_DREAMING),
     "tooltip": text("tooltips.idolForced", "你的回合开始后：将你控制的一张入梦中的卡牌上的1个梦境标记移动到伯克鲁格神像上",
                     "After your turn begins: move 1 dream from a dreaming card you control to Idol of Bokrug"),
     "steps": [choose_from("asset", with_dreams(dreaming_of(ME)), "d", [move_dream("$d", "$id")], label_key="moveDreamFrom")]},
    {"type": action(1),
     "criteria": criteria(CONTROLS_THIS, tag("TokensOnThis", [DREAM, tag("GreaterThanOrEqualTo", gv(1))]), exists("asset", SECRET_ASSET_YOURS)),
     "tooltip": text("tooltips.idolToSecrets", "将伯克鲁格神像上的所有梦境标记移动到你控制的一个具有使用(秘密)的支援上，作为秘密",
                     "Move all dreams from Idol of Bokrug to an asset you control with uses (secrets), as secrets"),
     "steps": [choose_from("asset", tag("AssetMatches", [tag("AssetControlledBy", ME), tag("AssetWithUseType", "Secret")]), "a",
                           [{"moveDream": {"from": "$id", "to": "$a", "as": "Secret", "amount": "all"}}], label_key="idolSecretsTo")]},
]}
text("labels.idolSecretsTo", "选择一个具有使用(秘密)的支援", "Choose an asset with uses (secrets)")

# ---------------------------------------------------------------- 实测（tests/batch_bc.py，核心 dream1216a）与剩下的问题
# 已测通：骑士被击败反应 / 无入梦中的卡牌不提供；长剑攻击伤害+1、击败后横置移除梦境、基本攻击击败不反应；
#   掌控梦境成功移除、失败不移除；魔典翻开入场反应移动梦境标记、快速抽牌花秘密横置；月面图花秘密调查、成功可移动或不移动、
#   失败不问；神像回合开始强制移入、满 5 不移、行动把梦境变成秘密、满 5 不能当目标、可当来源。
# 1. 14002 「其他调查员的伤害/恐惧可分配给骑士」（$controller 修正）单人测试局测不了，没实测。
# 2. 14003 实测击败窗口是 IfEnemyDefeated，来源是 UseAbilitySource iid (AssetSource id) 1：SourceIs (AbilitySource …)
#    比不上（Source 的 Eq 是结构相等），改用 SourceIsAbility (AbilityIs …)。官方 KhopeshOfTheAbyss 的写法可能有同样的问题。
# 3. 14008 「你所在地点一位调查员」的其他调查员部分同样单人测不了；$owner 当「你」。
# 4. 14017 onSuccess 的步骤在检定开始时就算好，可选的入梦中的卡牌是检定开始时的局面（实际影响很小）。
# 5. move_between 用 common.move_dream_between_yours：先选来源再选目标，个别情况选了来源后可能没有目标。
# 6. 14028 「作为秘密」是 RemoveTokens + PlaceTokens Secret，不受使用上限约束（实测 3+5=8）。
# 7. 14016 抽牌条件只看 CannotDrawCards，不看 CanManipulateDeck。
