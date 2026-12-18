"""幻梦之力 mod：F 直接打出、G 看梦境数（logic.py 末尾会并进来）。
F：14030 达尔库拉、14052 塔纳利昂的印记、14021 梦中顿悟、14071 幻梦境的呼唤
G：14048 塔纳利昂的帷幕；另 14034 双人夹击（与入梦无关，同批写）
入梦步骤见核心 Arkham/Custom/Steps.hs 的 runDreamStep；入梦规则 Arkham/Dreaming.hs。
"""
import json, os
from common import *

LOGIC = {}
TEXT = {}
def text(key, zh, en):
    TEXT[key] = {"zh": zh, "en": en}
    return "$mod.pod." + key

# --- 「具有梦境X的卡牌」：只有本包的卡有梦境值，按 card-stats.json 列卡号（游戏里的生成器读完整卡表；这里只放卡号和梦境值）
_SRC = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "card-stats.json"), encoding="utf-8"))["cards"]
DREAMING_VALUES = {c["code"]: c["dreaming"] for c in _SRC if "dreaming" in c}
def dreaming_codes(x=None):
    return [cc(n) for n, v in sorted(DREAMING_VALUES.items()) if x is None or v == x]
def dreaming_card(x=None):
    """CardMatcher：具有梦境X的卡（x=None：任何入梦卡）。空列表的 CardWithOneOf 什么都不匹配。"""
    return tag("CardWithOneOf", [tag("CardWithCardCode", c) for c in dreaming_codes(x)])
def in_hand_of(who):
    return tag("InHandOf", ["NotForPlay", who])
def hand_dreaming(who, x=None):
    """ExtendedCardMatcher：某人手牌中具有梦境X的卡。去掉场上已有同名唯一支援的卡（打不出来：12-18 夜测 F3，
    达尔库拉能选手里第二张达尔库拉，付完费用那张被「同名唯一支援放在一边」拿走）；达尔库拉、塔纳利昂的印记共用"""
    return tag("ExtendedCardMatches", [in_hand_of(who), tag("BasicCardMatch", dreaming_card(x)), tag("CardWithoutUniqueCopyInPlay")])
ME = tag("InvestigatorWithId", "$iid")      # 步骤里不用 You（select 的 You 是「当前行动的调查员」）
def card_exists(m): return tag("ExtendedCardExists", m)
def is_dreaming_expr(card):
    """表达式条件：这张卡是不是入梦卡（按卡号）"""
    return {"gt": [{"count": {"filter": {"in": dreaming_codes()}, "by": "cardCode", "kind": "card", "of": [card]}}, 0]}

# ---------------------------------------------------------------- F 直接打出

# 14030 达尔库拉：[action] 花费1-5资源并横置达尔库拉：谈判。选择你手牌中一张具有梦境X的卡牌（X=花费的资源数），打出，忽略所有费用。
#   拆成 5 条能力（X=1..5），费用里直接写 ResourceCost X：钱不够引擎自己不给用；手里没有梦境X的卡，条件不满足也不给用。
#   梦境X为空的 X（本包只有 2/3/4）条件永远不成立，保留是为了能力编号固定（核心的「入梦」手牌能力排在第 6 条）。
def dalkura(x):
    return {"type": action(1, "Parley", cost=[resource_cost(x), exhaust_cost()]),
            "criteria": criteria(CONTROLS_THIS, card_exists(hand_dreaming(YOU, x))),
            "tooltip": text(f"tooltips.dalkura{x}",
                            f"花费{x}资源并横置达尔库拉：谈判。选择你手牌中一张具有梦境{x}的卡牌，打出所选卡牌，忽略所有费用。",
                            f"Spend {x} resources and exhaust Dalkura: Parley. Choose a card in your hand with dreaming {x}. Play the chosen card, ignoring all costs."),
            "steps": [choose_from("card", hand_dreaming(ME, x), "c", [{"playDreaming": {"card": "$c", "iid": "$iid"}}],
                                  label_key=f"dalkuraPick{x}")]}
LOGIC["14030"] = {"_abilities": [dalkura(x) for x in range(1, 6)]}
for _x in range(1, 6):
    text(f"labels.dalkuraPick{_x}", f"选择你手牌中一张具有梦境{_x}的卡牌", f"Choose a card in your hand with dreaming {_x}")

# 14052 塔纳利昂的印记：永久。每位调查员仅限1张[[符印]]。
#   [reaction] 在你的回合结束时，如果你控制一张有至少5个梦境标记的入梦中的卡牌：从你的手牌打出一张具有梦境X的卡牌。
LOGIC["14052"] = {
    "def": {"limits": [tag("LimitPerTrait", ["Sigil", 1])]},
    "_abilities": [
        {"type": reaction(tag("TurnEnds", [WHEN, YOU])),
         "criteria": criteria(CONTROLS_THIS, exists("asset", with_dreams(DREAMING_YOURS, 5)), card_exists(hand_dreaming(YOU))),
         "tooltip": text("tooltips.sigilPlay", "在你的回合结束时，如果你控制一张有至少5个梦境标记的入梦中的卡牌：从你的手牌打出一张具有梦境X的卡牌。",
                         "When your turn ends, if you control a dreaming card with 5 or more dreams: play a card with dreaming X from your hand."),
         "steps": [choose_from("card", hand_dreaming(ME), "c", [{"playDreaming": {"card": "$c", "iid": "$iid"}}], label_key="sigilPick")]},
    ],
}
text("labels.sigilPick", "从你的手牌打出一张具有梦境X的卡牌", "Play a card with dreaming X from your hand")

# 14021 梦中顿悟：选择一位调查员，其查找自己牌库顶的9张卡牌，找出一张0级非弱点支援。该调查员打出该支援，
#   如同其具有梦境X（X=该支援的印刷资源费用）。该调查员混洗自己的牌库。
#   search 的 onFound 步骤里只有卡自己的绑定（没有 $iid、$who），所以「该调查员」从找到的牌的拥有者读回来。
#   入梦 amount ≤ 0（0 费支援）时核心直接打出；入梦中的卡牌已到上限时 dream 什么都不做（牌留在牌库里一起混洗）。
#   印刷费用为「–」的支援（塞勒菲斯骑士等入梦卡）找不到：「–」不是数值，X 无从取值（12-18 夜测 L2：之前按 X=0 直接入场，
#   骑士跳过梦境4的等待）。规则书没写明，作者授权夜间直接修；开发时按字面选此做法，可再改。CardWithCostAtLeast 0：没有费用的卡不匹配，0 费照常
INSIGHT_ASSET = tag("BasicCardMatch", tag("CardMatches", [tag("CardWithType", "AssetType"), tag("CardWithLevel", 0), tag("NonWeakness"),
                                                          tag("CardWithCostAtLeast", 0)]))
LOGIC["14021"] = {"_onPlay": [
    {"chooseFrom": {"query": {"kind": "investigator", "matcher": tag("Anyone")}, "bind": "who", "portraits": True,
                    "questionLabel": label("insightWho"), "steps": [
        {"let": "iid", "be": "$who"},                    # 由该调查员查找
        {"search": {"of": "$who", "zones": [{"zone": "topOfDeck", "amount": 9}], "matcher": INSIGHT_ASSET, "bind": "found",
                    "onFound": [
                        {"let": "iid", "be": {"get": "owner", "kind": "card", "of": "$found"}},
                        {"chooseFrom": {"over": "$founds", "kind": "card", "bind": "c", "questionLabel": label("insightPick"), "steps": [
                            {"let": "cost", "be": {"get": "printedCost", "kind": "card", "of": "$c"}},
                            {"dream": {"card": "$c", "iid": "$iid", "amount": "$cost"}}]}}]}}]}},
]}
text("labels.insightWho", "选择一位调查员，其查找自己牌库顶的9张卡牌", "Choose an investigator to search the top 9 cards of their deck")
text("labels.insightPick", "选择要打出的支援（如同其具有梦境X，X为其印刷资源费用）",
     "Choose an asset to play as if it had dreaming X (X = its printed resource cost)")

# 14071 幻梦境的呼唤：查找你牌库顶的9张卡牌，找出一张[[幻梦境]]卡牌并将其打出，其费用或梦境值减1。混洗你的牌库。
#   入梦卡：梦境值-1 入梦（不花行动）；其他卡：费用-1 打出。查找时就只认能打出的（入梦卡，或费用-1后打得起的非入梦卡）。
DREAMLANDS = tag("CardWithTrait", "Dreamlands")
CALL_MATCH = tag("ExtendedCardWithOneOf", [
    tag("BasicCardMatch", tag("CardMatches", [DREAMLANDS, dreaming_card()])),
    tag("PlayableCardWithCostReduction", ["NoAction", 1,
                                          tag("BasicCardMatch", tag("CardMatches", [DREAMLANDS, tag("NotCard", dreaming_card())]))]),
])
LOGIC["14071"] = {"_onPlay": [
    {"search": {"zones": [{"zone": "topOfDeck", "amount": 9}], "matcher": CALL_MATCH, "bind": "found", "onFound": [
        {"chooseFrom": {"over": "$founds", "kind": "card", "bind": "c", "questionLabel": label("callPick"), "steps": [
            {"if": is_dreaming_expr("$c"),
             "then": [{"dream": {"card": "$c", "reduce": 1}}],
             "else": [{"playCard": {"card": "$c", "discount": 1}}]}]}}]}},
]}
text("labels.callPick", "选择要打出的[[幻梦境]]卡牌（费用或梦境值减1）", "Choose a [[Dreamlands]] card to play (cost or dreaming value reduced by 1)")

# ---------------------------------------------------------------- G 看梦境数

# 14048 塔纳利昂的帷幕：快速。在你所在地点的一位调查员将要受到伤害和/或恐惧时打出。你控制的一张入梦中的卡牌上每有1个梦境标记，
#   本卡牌的费用减少1点。取消所有该伤害和/或恐惧。
#   时机同「恶魔之幸」：DealtDamageOrHorror #when（窗口是 WouldTakeDamageOrHorror source target 伤害 恐惧 → $w0..$w3）。
#   减费：手牌里的卡要有 InHandEffect 才收修正（同 Extensive Research）；减的量 = 梦境最多那张入梦中的卡牌上的梦境数，
#   每张入梦中的卡牌读梦境数（token:custom:dream）取最大。
VEIL_MINE = dreaming_of(tag("InvestigatorWithId", "$owner"))
VEIL_REDUCTION = {"max": {"map": "token:" + DREAM, "kind": "asset", "of": {"query": {"kind": "asset", "matcher": VEIL_MINE}}}}
LOGIC["14048"] = {
    "def": {"fastWindow": tag("DealtDamageOrHorror", [WHEN, tag("SourceIsCancelable", tag("AnySource")), tag("InvestigatorAt", YOUR_LOCATION)]),
            "outOfPlayEffects": ["InHandEffect"]},
    "_modifiers": [{"kind": "card", "matcher": tag("CardWithId", "$cardId"),
                    "let": [{"name": "veilReduce", "be": VEIL_REDUCTION}],
                    "modifiers": [tag("ReduceCostOf", [tag("CardWithId", "$cardId"), "$veilReduce"])]}],
    "_onPlay": [
        {"let": "victim", "be": {"field": "contents", "of": "$w1"}},
        {"when": {"gt": ["$w2", 0]}, "then": [push(tag("CancelDamage", ["$victim", "$w2"]))]},
        {"when": {"gt": ["$w3", 0]}, "then": [push(sub("HorrorMessage", "CancelHorror_", ["$victim", "$w3"]))]},
    ],
}

# ---------------------------------------------------------------- H 与入梦无关

# 14034 双人夹击：快速。在你所在地点的一位调查员攻击敌人时打出。本次攻击将你的[agility]加入执行检定的调查员的技能值。
#   如果该次攻击成功且超过难度至少2点，自动躲避受到攻击的敌人。
#   时机：攻击检定开始时（InitiatedSkillTest #when … WhileAttackingAnEnemy），同「事不过三」的写法。
LOGIC["14034"] = {
    "def": {"fastWindow": tag("InitiatedSkillTest", [WHEN, tag("InvestigatorAt", YOUR_LOCATION), tag("AnySkillType"), tag("AnySkillTestValue"),
                                                     tag("WhileAttackingAnEnemy", tag("AnyEnemy"))])},
    "_onPlay": [
        {"let": "agi", "be": {"get": "InvestigatorAgility", "kind": "investigator", "of": "$iid"}},   # 你的（修正后）敏捷
        {"let": "performer", "be": {"skillTest": "investigator"}},
        {"let": "attacked", "be": {"skillTest": "target"}},                                           # EnemyTarget
        {"withSkillTest": {
            "steps": [{"modify": {"target": tag("InvestigatorTarget", "$performer"), "modifiers": [tag("AnySkillValue", "$agi")]}}],
            "onSuccess": {"by": tag("GreaterThanOrEqualTo", gv(2)),
                          "steps": [push(sub("EvadeMessage", "EvadedTarget_", ["$performer", "$attacked"]))]}}},
    ],
}

# ---------------------------------------------------------------- 实测（tests/batch_fg.py，核心 dream1216a，12-16 全过）与遗留
# 已测：达尔库拉只给付得起且有对应入梦卡的 X、付 X 资源+横置、卡从手牌直接入场（playDreaming 不会留在手里）；
#   符印 4 梦境不触发、5 梦境回合结束触发并从手牌直接打出；梦中顿悟手电筒入梦 2（=印刷费用）；
#   召唤入梦卡梦境值 -1 不花资源、非入梦卡费用 -1 打出、选中的离开牌库；幕只剩 1 资源、4 梦境时可打出、伤害恐惧全取消（对照组受 1/1）；
#   双人夹击 4+2-2 对 2 成功 2 → 自动躲避（对照组不躲避）。
# 遗留：
# 1. 达尔库拉「花费1-5资源」是 5 条固定费用能力（X=1、5 在本包永远不出现）；合成一条要核心给 JSON 可变资源费用。
# 2. 梦中顿悟 / 召唤：入梦中的卡牌已到上限时 dream 步骤静默不做（牌随混洗回牌库），查找时没按上限过滤。未测 0 费支援（核心直接打出）。
# 3. 召唤的非入梦卡用 PlayableCardWithCostReduction NoAction 1 过滤（读 ActiveInvestigator），再 playCard 命名卡付费打出。
# 4. 幕取消后没发 CancelledOrIgnoredCardOrGameEffect 时机（JSON 没有 checkAfter 步骤词）。
# 5. 双人夹击：躲避消息在打出时就算好；敌人被这次攻击击败时未测。
# 6. 符印「每位调查员仅限1张[[符印]]」写成 def.limits LimitPerTrait Sigil 1，未测（本包只有这一张符印）。
