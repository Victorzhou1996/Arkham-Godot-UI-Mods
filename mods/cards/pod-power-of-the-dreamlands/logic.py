"""幻梦之力 mod：每张卡的规则（JSON 自定义卡语言）。gen.py 读这里的 LOGIC（卡号 → meta，"def" 键并进卡面）和 TEXT。
分组见同目录 README.md：
  A 普通入梦卡 / H 与入梦无关：本文件；B 移除梦境、C 移动梦境标记：logic_bc.py；D 梦境当费用、E 支援翻面：logic_de.py；
  F 直接打出、G 看梦境数：logic_fg.py。
"""
from common import *

LOGIC = {}
TEXT = {
    # 核心自动加的「入梦」手牌能力（Arkham/External/Mod.hs）的按钮文字：$mod.pod.dreamAction
    "dreamAction": {"zh": "入梦", "en": "Dream"},
    "labels.removeDreamFrom": {"zh": "选择要移除1个梦境标记的入梦中的卡牌", "en": "Choose a dreaming card to remove 1 dream from"},
    "labels.moveDreamFrom": {"zh": "选择要移走1个梦境标记的入梦中的卡牌", "en": "Choose a dreaming card to move 1 dream from"},
    "labels.moveDreamTo": {"zh": "选择要移入梦境标记的入梦中的卡牌", "en": "Choose a dreaming card to move the dream to"},
    "labels.placeDreamOn": {"zh": "选择要放置梦境标记的入梦中的卡牌", "en": "Choose a dreaming card to place the dream on"},
    "labels.flipFacedown": {"zh": "选择要翻至背面朝上的支援", "en": "Choose an asset to flip facedown"},
}
def text(key, zh, en):
    TEXT[key] = {"zh": zh, "en": en}
    return "$mod.pod." + key

def enemy_damage(eid, n=1):
    return push(sub("DamageMessage", "DealDamage_", [tag("EnemyTarget", eid), {
        "damageAssignmentSource": "$source", "damageAssignmentAmount": n, "damageAssignmentDamageEffect": "NonAttackDamageEffect",
        "damageAssignmentDirect": False, "damageAssignmentDelayed": False}]))

CAN_FIGHT = exists("enemy", tag("CanFightEnemy", SELF_SOURCE))

def fight_ability(key, zh, en, mods, cost=None, skill_type=None, extra=None):
    f = {"modifiers": mods}
    if skill_type:
        f["skill"] = skill(skill_type)
    f.update(extra or {})
    return {"type": action(1, "Fight", cost=cost), "criteria": criteria(CONTROLS_THIS, CAN_FIGHT), "triggersSkillTest": True,
            "tooltip": text("tooltips." + key, zh, en), "steps": [{"fight": f}]}

# ---------------------------------------------------------------- A 普通入梦卡

# 14013 梦铳：梦境2。快速。使用(4子弹)。入场时对任意地点的一个敌人造成1伤害；花1子弹攻击 +2[combat] 伤害+1
LOGIC["14013"] = {"_abilities": [
    {"type": reaction(tag("AssetEntersPlay", [WHEN, SELF])), "criteria": criteria(CONTROLS_THIS, exists("enemy", tag("AnyEnemy"))),
     "tooltip": text("tooltips.shotcasterEnter", "梦铳入场时：对任意地点的一个敌人造成1点伤害", "Somnium Shotcaster enters play: deal 1 damage to an enemy at any location"),
     "steps": [choose_from("enemy", tag("AnyEnemy"), "e", [enemy_damage("$e", 1)])]},
    fight_ability("shotcasterFight", "花费1子弹：攻击，+2[combat]，伤害+1", "Spend 1 ammo: Fight, +2 [combat], +1 damage",
                  [skill_mod("combat", 2), damage_dealt(1)], cost=use_cost("Ammo", 1)),
]}

# 14026 伊拉尼克之光：梦境2。快速。只能在你的回合打出。发现你所在地点1线索；然后附属到一个已揭示地点（每个地点限1张）：隐藏值-2
LIGHT_HERE = tag("LocationWithAttachedEvent", tag("EventWithId", "$id"))
LOGIC["14026"] = {
    "def": {"fastWindow": tag("DuringTurn", YOU)},
    "_onPlay": [
        {"discover": {"amount": 1}},
        choose_from("location", tag("LocationMatchAll", [tag("RevealedLocation"),
                                                         tag("NotLocation", tag("LocationWithAttachedEvent", tag("EventIs", cc(14026))))]),
                    "l", [{"place": {"target": tag("EventTarget", "$id"), "placement": tag("AttachedToLocation", "$l")}}],
                    label_key="lightAttach"),
    ],
    "_modifiers": [{"kind": "location", "matcher": LIGHT_HERE, "modifiers": [tag("ShroudModifier", -2)]}],
}
text("labels.lightAttach", "选择伊拉尼克之光要附属的地点", "Choose a location to attach Light of Ilarnek to")

# 14033 海盗的秘藏：梦境3。选你所在地点的一位调查员，查找其牌库顶9张找一张[[道具]]：加入手牌，或弃掉并获得等于其印刷费用的资源
LOGIC["14033"] = {"_onPlay": [
    # search 的 onFound 只认步骤列表，里面只有卡自己的绑定（$found / $founds），「该调查员」从找到的牌的拥有者读
    choose_from("investigator", tag("InvestigatorAt", tag("LocationWithInvestigator", ME)), "who", [
        {"search": {"of": "$who", "zones": [{"zone": "topOfDeck", "amount": 9}], "matcher": tag("CardWithTrait", "Item"),
                    "bind": "found", "onFound": [
                        {"let": "iid", "be": {"get": "owner", "kind": "card", "of": "$found"}},
                        choose([option("cacheToHand", [push(tag("AddToHand", ["$iid", ["$found"]]))]),
                                option("cacheForResources", [
                                    {"discardCard": {"card": "$found"}},
                                    {"let": "cost", "be": {"get": "printedCost", "kind": "card", "of": "$found"}},
                                    gain_resources("$cost", "$iid")])], question="cacheWhat")]}}],
        label_key="cacheWho"),
]}
text("labels.cacheWho", "选择你所在地点的一位调查员", "Choose an investigator at your location")
text("labels.cacheWhat", "找到的道具卡", "The Item card found")
text("labels.cacheToHand", "加入手牌", "Add it to hand")
text("labels.cacheForResources", "弃掉，并获得等于其印刷费用的资源", "Discard it and gain resources equal to its printed cost")

# 14040 天海之刃：梦境2。攻击 +2[combat]；受攻击的敌人横置则伤害+1；成功获得1资源
#   先选敌人再攻击：横置与否在选的那一刻就知道（卡文「受到攻击的敌人处于横置状态」）
BLADE_FIGHT = lambda extra: {"fight": {"matcher": tag("EnemyWithId", "$e"), "modifiers": [skill_mod("combat", 2)] + extra,
                                       "onSuccess": {"steps": [gain_resources(1)]}}}
LOGIC["14040"] = {"_abilities": [
    {"type": action(1, "Fight"), "criteria": criteria(CONTROLS_THIS, CAN_FIGHT), "triggersSkillTest": True,
     "tooltip": text("tooltips.bladeFight", "攻击，+2[combat]；敌人横置则伤害+1；成功获得1资源",
                     "Fight, +2 [combat]; +1 damage if the enemy is exhausted; gain 1 resource if you succeed"),
     "steps": [choose_from("enemy", tag("CanFightEnemy", SELF_SOURCE), "e", [
         {"if": {"kind": "enemy", "matcher": tag("EnemyMatchAll", [tag("EnemyWithId", "$e"), tag("ExhaustedEnemy")])},
          "then": [BLADE_FIGHT([damage_dealt(1)])], "else": [BLADE_FIGHT([])]}])]},
]}

# 14061 安宁之梦：梦境2。弃掉你威胁区域的一张非险境、非弱点诡计，或者治愈1伤害和1恐惧
#   步骤里的「你」写 ME（$iid）：入梦卡梦醒时打出，You 是当前行动的调查员，不一定是这张卡的主人
#   （12-18 夜测 F4：温蒂的安宁之梦梦醒时只给治疗，威胁区的身陷火线选不到）
#   核心的诡计匹配器没有「带某关键词」（险境只有卡牌匹配器 CardWithoutKeyword），所以按卡号排除印着险境的诡计。
#   之前写的 TreacheryWithKeyword / NonWeaknessTreachery 核心里没有，整条匹配器读不出来，永远算「没有」：
#   「弃掉诡计」从来不出现（12-18 夜测 F4；旧用例靠寒战自己弃掉蒙混过关）。
#   险境卡号：rules-work/engine/rules 的 Treachery/CardDefs 里带 peril / Keyword.Peril 的定义，并上卡表英文以 Peril. 开头关键词的诡计（12-18）
PERIL_TREACHERIES = """
    01135 01178 02085 02101 02221 02256 02259 03082 03084a 03084b 03084c 03084d 03104 03145 03186 03187 03340 03341
    03342 04082 04092 04093 04144 04189 04215 05108 05183 05185 05269 05270 05312 05343 06087 06088 06089 06090 06314
    06315 06316 06317 06319 06320 06321 06322 07100 07101 07335 07336 08586 08704 08705 09559 09589 09678 09718 09725
    09751 10624 10649 11669 11717 11719 11743 12124 12195 13101 51062 51064 51072 52011 52012 52013 52039 52057 52058
    52065 52070 52071 52072 52073 52074 52076 53060 53065 53075 54040 54065 70055 70061 72014 73046 73058 82031 82032
    83053 84030 87049 88040a 88040b 88040c 88053a 88053b 90077
""".split()
PEACE_TREACHERY = tag("TreacheryMatches", [tag("TreacheryInThreatAreaOf", ME), tag("TreacheryIsNonWeakness"),
                                           tag("NotTreachery", tag("TreacheryOneOf", [tag("TreacheryIs", "c" + c) for c in PERIL_TREACHERIES]))])
LOGIC["14061"] = {"_onPlay": [
    choose([option("peaceDiscard", [choose_from("treachery", PEACE_TREACHERY, "t",
                                                [push(tag("Discard", ["$iid", "$source", tag("TreacheryTarget", "$t")]))])],
                   cond={"kind": "treachery", "matcher": PEACE_TREACHERY}),
            option("peaceHeal", [heal_damage(tag("InvestigatorTarget", "$iid"), 1), heal_horror(tag("InvestigatorTarget", "$iid"), 1)])],
           question="peaceWhat"),
]}
text("labels.peaceWhat", "安宁之梦", "Dreams of Peace")
text("labels.peaceDiscard", "弃掉你威胁区域的一张非险境、非弱点诡计", "Discard a non-peril, non-weakness treachery from your threat area")
text("labels.peaceHeal", "治愈1点伤害和1点恐惧", "Heal 1 damage and 1 horror")

# ---------------------------------------------------------------- H 与入梦无关

# 14042 登船突击队：攻击 +3[combat] 伤害+2；结算后可以横置你控制的一个[[盟友]]支援，再结算一次
READY_ALLY = tag("AssetMatches", [tag("AssetControlledBy", ME), tag("AssetWithTrait", "Ally"), tag("AssetReady")])
BOARDING_FIGHT = {"fight": {"modifiers": [skill_mod("combat", 3), damage_dealt(2)]}}
#   卡面带攻击行动（def 的 actions）：核心打出检查（Helpers/Playable.hs「Fight actions check」）就会查你能不能攻击，
#   所在地点没有能攻击的敌人时不给打出（12-18 夜测 F2：之前没有，白花 3 资源和 1 行动）
LOGIC["14042"] = {
    "def": {"actions": ["Fight"]},
    "_onPlay": [
        BOARDING_FIGHT,
        {"when": {"kind": "asset", "matcher": READY_ALLY}, "then": [
            choose([option("boardingAgain", [choose_from("asset", READY_ALLY, "a", [exhaust(tag("AssetTarget", "$a")), BOARDING_FIGHT])]),
                    option("boardingDone", [])], question="boardingWhat")]},
    ],
}
text("labels.boardingWhat", "登船突击队", "Boarding Party")
text("labels.boardingAgain", "横置你控制的一个盟友支援，再结算一次", "Exhaust an Ally asset you control to resolve it again")
text("labels.boardingDone", "不再结算", "Do not")

# 其余几组写在各自的文件里（没有就跳过）
for mod in ("logic_bc", "logic_de", "logic_fg"):
    try:
        m = __import__(mod)
    except ModuleNotFoundError:
        continue
    LOGIC.update(m.LOGIC)
    TEXT.update(m.TEXT)
