"""《睡谷传说》JSON mod 包生成器（2026-12-14，docs/MOD-SCENARIO-SLEEPY-HOLLOW.md）。
卡面数据照核心里 Haskell 版（library/Arkham/Homebrew/TheLegendOfSleepyHollow/CardDefs）一张张抄。
python -I gen.py  →  manifest.json"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from logic import LOGIC, tag, sub, YOU, GEIST, IGNORE_FORCED, ANY_DOOM_L, memory, push, damage, horror

P = ":slh:"
def code(n): return f"{P}{n:03d}"
def cc(n): return "c" + code(n)          # 引擎 JSON 里卡号带 c 前缀
def gv(n, per=False): return {"tag": "PerPlayer" if per else "Static", "contents": n}
def kw(*ks): return [{"tag": k} for k in ks]
def name(t, sub=None): return {"title": t, "subtitle": sub}

cards = []
def card(n, typ, title, sub=None, d=None, meta=None):
    c = {"code": code(n), "kind": "json", "type": typ, "name": title, "def": dict(d or {})}
    if sub: c["def"]["name"] = name(title, sub)
    # 剧本里的故事资产（伊卡博德、书、悬赏）和 Haskell 版 storyAsset 一样带遭遇组：被弃置/调查员被击败时的去向由它决定
    if n in (13, 14, 28): c["def"]["encounterSet"] = "slh"
    meta = dict(meta or {})
    meta.update(LOGIC.get(n, {}))
    if meta: c["meta"] = meta
    cards.append(c)

# --- 地点（006–011）：都是「睡谷」特性，开局未揭示，连接不变
def loc(n, title, sym, conns, shroud, clues, traits=("SleepyHollow",), vp=None, meta=None):
    d = {"revealedName": name(title), "cardTraits": list(traits), "revealedCardTraits": list(traits),
         "doubleSided": True, "locationSymbol": sym, "locationRevealedSymbol": sym,
         "locationConnections": conns, "locationRevealedConnections": conns}
    if vp: d["victoryPoints"] = vp
    m = {"shroud": shroud, "revealClues": gv(clues, True)}
    m.update(meta or {})
    card(n, "location", title, d=d, meta=m)

loc(6, "Van Tassel Farmstead", "Square", ["T"], 3, 1)
loc(7, "Major Andre's Tree", "T", ["Square", "Equals"], 2, 1)
loc(8, "Wiley's Swamp", "Equals", ["T", "Plus", "Squiggle", "Trefoil"], 3, 2)
loc(9, "Derelict Schoolhouse", "Squiggle", ["Equals", "Trefoil"], 3, 3)
loc(10, "Old Dutch Church", "Plus", ["Equals"], 3, 2, traits=("SleepyHollow", "Blessed"), vp=1)
loc(11, "White Plains", "Trefoil", ["Equals", "Squiggle"], 4, 1, vp=1)

# --- 密谋、场景
card(2, "agenda", "On the Wings of the Wind", d={"stage": 1},
     meta={"stage": 1, "doom": gv(5), "keepLocationDoom": True, "advanceDeck": False})
card(3, "act", "The Tale of Ichabod Crane", d={"stage": 1},
     meta={"stage": 1, "advanceCost": {"tag": "GroupClueCost", "contents": [gv(3, True), {"tag": "LocationIs", "contents": cc(9)}]}})
card(4, "act", "The Hessian Horseman", d={"stage": 2}, meta={"stage": 2})
card(5, "act", "Banishing the Spectre", d={"stage": 3}, meta={"stage": 3})

# --- 敌人
def enemy(n, title, traits, f, h, e, dmg, hor, kws, sub=None, per_h=False, extra=None, meta=None):
    d = {"cardTraits": traits, "fight": gv(f), "health": gv(h, per_h), "evade": gv(e), "keywords": kw(*kws)}
    if dmg: d["healthDamage"] = gv(dmg)
    if hor: d["sanityDamage"] = gv(hor)
    d.update(extra or {})
    card(n, "enemy", title, sub, d, meta)

enemy(12, "The Headless Horseman", ["Monster", "Geist", "Elite"], 3, 2, 3, 1, 1, ["Hunter"],
      sub="The Spectre of Sleepy Hollow", per_h=True, extra={"unique": True, "victoryPoints": 2})
enemy(18, "Decapitated Victim", ["Monster", "Geist"], 2, 1, 3, 0, 2, ["Hunter", "Aloof"])
enemy(19, "Disembodied Skull", ["Monster", "Geist"], 1, 1, 3, 0, 1, ["Hunter", "Aloof"])
enemy(20, "Hessian Spectre", ["Monster", "Geist"], 4, 3, 2, 1, 1, ["Hunter", "Alert"])
enemy(25, "Secretive Hag", ["Humanoid", "Witch"], 3, 2, 4, 1, 1, ["Hunter", "Aloof"])
enemy(27, "Witch of the Hollow", ["Humanoid", "Witch"], 3, 3, 2, 1, 1, ["Retaliate"])

# --- 诡计
def treachery(n, title, traits, meta=None):
    card(n, "treachery", title, d={"cardTraits": traits}, meta=meta)
treachery(15, "Accursed Hollow", ["Curse"])
treachery(16, "Bewitched", ["Hex", "Curse"])
treachery(17, "Burgeoning Evil", ["Power", "Hex"])
treachery(21, "Hurled Pumpkin", ["Scheme"])
treachery(22, "Looming Spirit", ["Scheme", "Curse"])
treachery(23, "Marked by the Horseman", ["Scheme"])
treachery(24, "Quickening Ritual", ["Hex", "Curse"])
treachery(26, "Whispers on the Wind", ["Hex", "Terror"])

# --- 故事支援
card(13, "asset", "Ichabod Crane", sub="A Man of Superstition",
     d={"cost": {"tag": "StaticCost", "contents": 4}, "cardTraits": ["Ally", "Geist"],
        "skills": [{"tag": "SkillIcon", "contents": "SkillWillpower"}, {"tag": "SkillIcon", "contents": "SkillIntellect"}, {"tag": "WildIcon"}],
        "slots": ["AllySlot"], "unique": True, "deckRestrictions": [{"tag": "PerDeckLimit", "contents": 1}]})
card(14, "encounterasset", "Ichabod's Books", d={"cardTraits": ["Item", "Tome"], "unique": True})
card(28, "asset", "Van Brunt's Reward", d={"permanent": True, "cost": {"tag": "StaticCost", "contents": 0}, "cardTraits": ["Boon"],
                                            "keywords": kw("Permanent"), "deckRestrictions": [{"tag": "PerDeckLimit", "contents": 1}]})

counts = {15: 2, 16: 4, 17: 3, 18: 3, 20: 3, 21: 3, 22: 2, 23: 3, 24: 4, 26: 3, 27: 3}
bag_std = ["PlusOne", "PlusOne", "Zero", "Zero", "Zero", "MinusOne", "MinusOne", "MinusOne", "MinusTwo", "MinusTwo",
           "MinusThree", "MinusThree", "MinusFour", "MinusFour", "MinusFive", "MinusSix",
           "Skull", "Skull", "Skull", "Cultist", "Tablet", "ElderThing", "AutoFail", "ElderSign"]
bag_hard = ["PlusOne", "Zero", "Zero", "Zero", "MinusOne", "MinusOne", "MinusOne", "MinusTwo", "MinusTwo",
            "MinusThree", "MinusThree", "MinusFour", "MinusFour", "MinusFive", "MinusSix", "MinusEight",
            "Skull", "Skull", "Skull", "Cultist", "Tablet", "ElderThing", "AutoFail", "ElderSign"]
ANY_DOOM = {"tag": "LocationWithDoom", "contents": {"tag": "GreaterThan", "contents": gv(0)}}
doomed_locations = {"query": {"kind": "location", "matcher": ANY_DOOM}, "mode": "count"}
# 「把这枚标记改为 −4」（困难、专家 −5）
def token_choice(label, step, token):
    """和 Haskell 版一样的两个选项；「改成 −4/−5」的标签里带难度对应的数（i18n 的 count=i:N.0）"""
    def opts(n):
        return {"choose": {"options": [{"label": label, "steps": [step]},
                                       {"label": f"$theLegendOfSleepyHollow.scenario.{token}.label.worsenToken count=i:{n}.0", "steps": [WORSEN]}]}}
    return {"if": {"in": ["$difficulty", ["Hard", "Expert"]]}, "then": [opts(5)], "else": [opts(4)]}
WORSEN = {"if": {"in": ["$difficulty", ["Hard", "Expert"]]},
          "then": [{"chaosTokenEffect": {"token": "$token", "modifier": tag("ChaosTokenFaceModifier", ["MinusFive"])}}],
          "else": [{"chaosTokenEffect": {"token": "$token", "modifier": tag("ChaosTokenFaceModifier", ["MinusFour"])}}]}
scenario = {
    "code": code(1), "name": "The Legend of Sleepy Hollow", "sideStory": True,
    "layout": [".              whitePlains      derelictSchoolhouse",
               "oldDutchChurch wileysSwamp      .",
               ".              majorAndresTree  vanTasselFarmstead"],
    # 开场故事：和 Haskell 版 PreScenarioSetup 的 flavor 一样（i18n 键，文字在游戏的本地化里）
    "intro": {"title": "$theLegendOfSleepyHollow.scenario.intro.title",
              "body": [{"tag": "HeaderEntry", "key": "theLegendOfSleepyHollow.scenario.intro.title", "level": 1},
                       {"tag": "I18nEntry", "key": "theLegendOfSleepyHollow.scenario.intro.body", "variables": {}}]},
    "chaosBag": {"easy": bag_std, "standard": bag_std, "hard": bag_hard, "expert": bag_hard},
    "tokens": {
        "Skull": {"value": [{"add": [1, doomed_locations]}, {"add": [2, doomed_locations]}]},
        "Cultist": {"value": [2, 3], "onResolve": [
            {"when": {"kind": "location", "matcher": tag("LocationMatchAll", [tag("LocationWithInvestigator", tag("InvestigatorWithId", "$iid")), ANY_DOOM_L])},
             "then": [token_choice("$label.takeDamage count=i:1.0", damage(1), "cultist")]}]},
        "Tablet": {"value": [2, 3], "onResolve": [
            {"when": {"kind": "enemy", "matcher": tag("EnemyMatchAll", [GEIST, tag("EnemyAt", tag("LocationWithInvestigator", tag("InvestigatorWithId", "$iid")))])},
             "then": [token_choice("$label.takeHorror count=i:1.0", horror(1), "tablet")]}]},
        "ElderThing": {"value": [3, 4], "onResolve": [
            {"query": {"kind": "enemy", "matcher": tag("EnemyIs", "c:slh:012")}, "mode": "first", "bind": "horseman"},
            {"when": {"in": [{"skillTest": "action"}, ["Fight", "Evade"]]}, "then": [
                {"when": {"eq": [{"skillTest": "target"}, tag("EnemyTarget", "$horseman")]}, "then": [push(tag("SkillTestMessage", tag("FailSkillTest_")))]}]}]},
    },
    "setup": {
        "encounterDeck": [{"code": code(n), "count": k} for n, k in sorted(counts.items())],
        "setAside": [code(13), code(14), {"code": code(19), "count": 2}, {"code": code(25), "count": 2}, {"code": code(28), "count": 4}],
        "outOfPlay": [code(12)],
        "locations": [{"code": code(6), "label": "vanTasselFarmstead", "start": True},
                      {"code": code(7), "label": "majorAndresTree"}, {"code": code(8), "label": "wileysSwamp"},
                      {"code": code(9), "label": "derelictSchoolhouse"}, {"code": code(10), "label": "oldDutchChurch"},
                      {"code": code(11), "label": "whitePlains"}],
        "acts": [code(3), code(4), code(5)],
        "agendas": [code(2)],
    },
    "resolutions": {
        "none": {"steps": [push(tag("ScenarioResolution", tag("Resolution", 1)))], "end": False},
        "1": {"steps": [{"record": {"key": tag("HomebrewCampaignLogKey", "slh.TheHeadlessHorsemanContinuesToHauntSleepyHollow")}}], "xp": True,
              "story": "$theLegendOfSleepyHollow.scenario.resolutions.resolution1"},
        "2": {"steps": [{"record": {"key": tag("HomebrewCampaignLogKey", "slh.TheInvestigatorsBanishedTheHeadlessHorseman")}}], "xp": True,
              "story": "$theLegendOfSleepyHollow.scenario.resolutions.resolution2",
              "rewards": [{"card": code(28), "to": "each", "label": "$theLegendOfSleepyHollow.scenario.resolutions.label.addToDeck", "declineLabel": "$theLegendOfSleepyHollow.scenario.resolutions.label.declineReward"},
                          {"card": code(13), "to": "one", "declineLabel": "$theLegendOfSleepyHollow.scenario.resolutions.label.declineReward"}]},
    },
}
# 引擎里带字段名的构造器（ForcedAbility {window} 这种）JSON 是把字段平铺在 tag 旁边，不放进 contents；
# logic.py 里图省事写成 tag("ForcedAbility", {"window": …})，这里统一摊平。不摊平引擎读不出来、整条能力被静默丢掉。
RECORDS = {"ForcedAbility", "ReactionAbility", "Objective", "SkillModifier", "FastAbility'", "ActionAbility"}
NULLARY = {"When", "After", "AtIf"}   # Timing 全是无参构造器，引擎 JSON 里是裸字符串
def flatten(v):
    if isinstance(v, dict) and len(v) == 1 and v.get("tag") in NULLARY:
        return v["tag"]
    if isinstance(v, dict):
        v = {k: flatten(x) for k, x in v.items()}
        c = v.get("contents")
        if v.get("tag") in RECORDS and isinstance(c, dict) and "tag" not in c:
            v = {"tag": v["tag"], **c}
        return v
    if isinstance(v, list):
        return [flatten(x) for x in v]
    return v
# 每条能力的提示文字和「会做技能检定」标记，按 Haskell 版的顺序（withI18nTooltip / hauntedI / skillTestAbility）
TIPS = {2: [("onTheWingsOfTheWind.doom", 0)], 5: [("banishingTheSpectre.banish", 1)],
        6: [("vanTasselFarmstead.hospitality", 0), ("vanTasselFarmstead.parley", 1)],
        7: [("majorAndresTree.haunted", 0), ("majorAndresTree.resign", 0)],
        8: [("wileysSwamp.haunted", 0), ("wileysSwamp.path", 1)],
        9: [("derelictSchoolhouse.haunted", 0), ("derelictSchoolhouse.history", 0)],
        10: [("oldDutchChurch.name", 1)],
        11: [("whitePlains.haunted", 0), ("whitePlains.spawn", 0), ("whitePlains.skull", 1)],
        12: [("theHeadlessHorseman.flee", 0), ("theHeadlessHorseman.soul", 0)],
        13: [("ichabodCrane.vigil", 0)], 14: [("ichabodsBooks.divination", 1)],
        15: [("accursedHollow.haunted", 0), ("accursedHollow.banish", 0)],
        16: [("bewitched.break", 1)], 18: [("decapitatedVictim.haunted", 0)], 19: [("disembodiedSkull.story", 1)],
        23: [("markedByTheHorseman.shake", 1)], 24: [("quickeningRitual.surge", 0), ("quickeningRitual.break", 1)],
        25: [("secretiveHag.discard", 0), ("secretiveHag.witch", 0)], 27: [("witchOfTheHollow.doom", 0), ("witchOfTheHollow.curse", 0)]}
for c in cards:
    n = int(c["code"].rsplit(":", 1)[1])
    for ab, (key, trig) in zip(c.get("meta", {}).get("_abilities", []), TIPS.get(n, [])):
        ab.setdefault("tooltip", "$theLegendOfSleepyHollow.scenario.tooltips." + key)
        if trig:
            ab.setdefault("triggersSkillTest", True)
# 卡面文字和卡图：照官方《睡谷传说》（fan-zh-cards 的中文卡面、artstore 里 html 版的中文原图，不重绘），卡号换成 :slh:NNN
# 两种跑法：
#   独立运行（默认）：卡面读 i18n/fronts-src.json，卡图、结局图用 art/ 里现成的。拿到本仓库就能跑。
#   在游戏仓库里重出：ARKHAM_UI_ROOT=<游戏仓库> python -I gen.py，卡面、卡图、结局图都从游戏的数据里重新取。
here0 = os.path.dirname(os.path.abspath(__file__))
ROOT = os.environ.get("ARKHAM_UI_ROOT", "")
if ROOT and not ROOT.endswith(("/", "\\")):
    ROOT += "/"
STANDALONE = not (ROOT and os.path.exists(ROOT + "artstore/index.json"))
OFF = ":the-legend-of-sleepy-hollow:"
if STANDALONE:
    fan = {c["code"]: c for c in json.load(open(os.path.join(here0, "i18n", "fronts-src.json"), encoding="utf-8"))["cards"]}
    art_index = {}
else:
    fan = {c["code"]: c for c in json.load(open(ROOT + "app/assets/data/fan-zh-cards.json", encoding="utf-8-sig")) if c["code"].startswith(OFF)}
    art_index = json.load(open(ROOT + "artstore/index.json", encoding="utf-8"))["paths"]
HB = "game/frontend/dist/img/arkham/homebrew/the-legend-of-sleepy-hollow/"
def art_file(num):
    if STANDALONE:
        f = os.path.join(here0, "art", num + ".webp")
        return f if os.path.exists(f) else None
    for path in (HB + "zh/cards/" + num + ".avif", HB + "cards/" + num + ".avif"):
        if path in art_index:
            return ROOT + "artstore/" + art_index[path]["file"]
    return None
def copy_art(src, dest):
    if os.path.abspath(src) != os.path.abspath(dest):
        shutil.copyfile(src, dest)
os.makedirs(os.path.join(here0, "art"), exist_ok=True)
import shutil
for c in cards:
    num = c["code"].rsplit(":", 1)[1]
    if OFF + num in fan:
        front = json.loads(json.dumps(fan[OFF + num]).replace(OFF, ":slh:"))
        front["pack_code"] = "slh"
        c["front"] = front
    for side, key in (("", "art"), ("b", "artBack")):
        f = art_file(num + side)
        if f:
            dest = os.path.join(here0, "art", num + side + ".webp")
            copy_art(f, dest)
            c[key] = "art/" + num + side + ".webp"
            # 场景、密谋是横卡；html 版的正面图存成竖的（卡侧着放在里面），直接用会转 90 度显示（作者 12-15「场景和密谋篇的方向有问题」）。
            # 竖的就顺时针转正成横图，和官方场景、密谋卡图一样
            if c["type"] in ("act", "agenda") and not STANDALONE:
                from PIL import Image
                im = Image.open(dest)
                if im.height > im.width:
                    im.rotate(-90, expand=True).save(dest, "WEBP", quality=92)
# 卡面登记照原版核心（GPT 卡面核对 docs/gpt-reports/gpt-slh-20261215-cards.md，12-15）：
# 遭遇组都写 slh（013/014/028 原来就有），组内张数照 Haskell 版；老荷兰教堂揭示面没有「祝福」；范布伦特的奖赏是永久支援，没有费用
QUANTITY = {6: 1, 7: 1, 8: 1, 9: 1, 10: 1, 11: 1, 12: 1, 13: 1, 14: 1, 15: 2, 16: 4, 17: 3, 18: 3, 19: 2, 20: 3, 21: 3, 22: 2, 23: 3, 24: 4, 25: 2, 26: 3, 27: 3, 28: 4}
for c in cards:
    n = int(c["code"].rsplit(":", 1)[1])
    if 2 <= n <= 28:
        c["def"]["encounterSet"] = "slh"
    if n in QUANTITY:
        c["def"]["encounterSetQuantity"] = QUANTITY[n]
    if n == 10:
        c["def"]["revealedCardTraits"] = ["SleepyHollow"]
    if n == 28:
        c["def"]["cost"] = None
# 卡面中文：GPT 意译（i18n/slh-text.json 的 ":slh:NNN.字段"），再用官方 0712 用词（i18n/slh-terms-0712.json：涌动、冷漠、猎手、反击、警戒）覆盖
def load_i18n():
    out = {}
    for f in ("slh-text.json", "slh-terms-0712.json"):
        path = os.path.join(here0, "i18n", f)
        if os.path.exists(path):
            out.update(json.load(open(path, encoding="utf-8")))
    return out
I18N = load_i18n()
for c in cards:
    front = c.get("front")
    if not front:
        continue
    for key, value in I18N.items():
        if key.startswith(c["code"] + ".") and value.get("zh"):
            front[key[len(c["code"]) + 1:]] = value["zh"]
# 选剧本列表：中文名标「mod 版」，封面借官方睡谷传说
# 文字由 mod 自带（12-15）：剧本 key = mod.slh，前端把包里 text.json 挂在 mod.slh. 下（键名同官方 theLegendOfSleepyHollow.*
# 的子树）；卡和剧本里的 "$theLegendOfSleepyHollow.…" 都换成 "$mod.slh.…"（写 manifest 时整体替换）
scenario["key"] = "mod.slh"
# 战役里当支线插进去（核心 SideStory.Definition.modSideStory）：每人 2 经验，同官方睡谷传说
scenario["sideStoryCost"] = 2
scenario["nameZh"] = "睡谷传说（mod 版）"
scenario["cover"] = "fan-the-legend-of-sleepy-hollow-001"
# 专用结局图（作者 12-15「睡谷需要有专用的结局图」，GPT 画、作者 12-16「可以用」；inbox/art/endings-slh-1215）
for _r in (1, 2):
    if not STANDALONE:
        shutil.copyfile(ROOT + f"inbox/art/endings-slh-1215/resolution{_r}/full.webp", os.path.join(here0, "art", f"ending-{_r}.webp"))
scenario["endings"] = {"resolution1": "art/ending-1.webp", "resolution2": "art/ending-2.webp"}
# 冒险参考卡（剧本左上角名字悬停、点开看的那张：各难度混沌标记效果）。12-18 主工程：mod 版没有这张卡，名字悬停、点开都没东西，
# 自带的睡谷有。它不是核心的卡，挂在剧本的 "reference" 上（前端 ModLoader 登记成卡号同剧本的卡面 + 卡图，不交核心、不算指纹）：
# front 同卡牌的 front（fan-zh-cards 里官方睡谷 001 的中文卡面，非官方翻译 + 英文原文），art / artBack 是 html 版中文原图
ref_front = json.loads(json.dumps(fan[OFF + "001"]).replace(OFF, ":slh:"))
ref_front["pack_code"] = "slh"
for key, value in I18N.items():
    if key.startswith(":slh:001.") and value.get("zh"):
        ref_front[key[len(":slh:001."):]] = value["zh"]
scenario["reference"] = {"front": ref_front}
for side, key in (("", "art"), ("b", "artBack")):
    f = art_file("001" + side)
    if f:
        copy_art(f, os.path.join(here0, "art", "001" + side + ".webp"))
        scenario["reference"][key] = "art/001" + side + ".webp"
cards = flatten(cards)
scenario = flatten(scenario)
manifest = {
    "id": "slh", "version": "0.4.2", "api": 2, "dev": True,
    # 发过的 0.3 / 0.4 / 0.4.1 的旧指纹（1.0.0 之前按整个文件夹算）：这几版和 0.4.2 规则指纹一样（rules-0e934518…，只差卡图、结局图、
    # 冒险参考卡），用它们存的档照样能读
    "compatSha256": ["2e640591269908f5a625b277264344843e656173ba4cc52a14dc7e8755d94804",   # 0.3
                     "cb642ba112609cd379ba29ac3e6547eafd9fee2a456df507aa2d7e26f8dadddb",   # 0.4
                     "0127d70fa88fb075b4582e31027bbcb00e47a7741b4297b7c0af3e57a1edb045"],  # 0.4.1
    "name": {"zh": "睡谷传说（JSON mod 试做）", "en": "The Legend of Sleepy Hollow (JSON mod trial)"},
    "about": {"zh": "把核心里的《睡谷传说》改写成 JSON mod 的试做包；非官方翻译。", "en": "Trial: The Legend of Sleepy Hollow rewritten as a JSON mod."},
    "cards": cards, "scenarios": [scenario],
}
here = os.path.dirname(os.path.abspath(__file__))
manifest = json.loads(json.dumps(manifest).replace('"$theLegendOfSleepyHollow.', '"$mod.slh.').replace('"theLegendOfSleepyHollow.', '"mod.slh.'))
# text.json：还没有就从游戏现在的文字表起一份（中文非官方翻译 + 英文原文）；有了（GPT 意译、主工程核对过的）就不动
text_file = os.path.join(here, "text.json")
if I18N:
    # 文字表（mod.slh.*）：GPT 意译 + 0712 用词。theLegendOfSleepyHollow.X → X；slh.key.X / slh.remembered.X / slh.traits.X 原样去掉 slh.
    # （mod 记的日志键 "slh.X" 前端找 mod.slh.key.x，记的回忆 "slh.X" 找 mod.slh.remembered.x）
    texts = {}
    for key, value in I18N.items():
        if key.startswith("theLegendOfSleepyHollow."):
            texts[key[len("theLegendOfSleepyHollow."):]] = value
        elif key.startswith("slh."):
            texts[key[4:]] = value
    json.dump(dict(sorted(texts.items())), open(text_file, "w", encoding="utf-8", newline="\n"), ensure_ascii=False, indent=1)
    print(len(texts), "texts (i18n)")
elif not os.path.exists(text_file):
    def flat(d, path=""):
        if isinstance(d, dict):
            for k, v in d.items():
                yield from flat(v, path + "." + k if path else k)
        else:
            yield path, d
    P = "theLegendOfSleepyHollow."
    def load(f):
        d = json.load(open(ROOT + "app/assets/data/" + f, encoding="utf-8-sig"))
        return {k[k.index(P) + len(P):]: v for k, v in flat(d) if P in k and isinstance(v, str)}
    zh = {**load("locale-zh-unofficial.json"), **load("locale-zh-extra.json")}
    en = load("locale-en-homebrew.json")
    texts = {k: {"zh": zh.get(k) or "", "en": en.get(k) or ""} for k in sorted(set(zh) | set(en))}
    json.dump(texts, open(text_file, "w", encoding="utf-8", newline="\n"), ensure_ascii=False, indent=1)
    print(len(texts), "texts")
json.dump(manifest, open(os.path.join(here, "manifest.json"), "w", encoding="utf-8", newline="\n"), ensure_ascii=False, indent=1)
print(len(cards), "cards")
