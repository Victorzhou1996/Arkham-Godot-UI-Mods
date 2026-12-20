"""幻梦之力（Power of the Dreamlands）JSON mod 包生成器（2026-12-16）。
说明见同目录 README.md；卡表 cards-src.json（官方中文）。
入梦规则在核心（Arkham/Dreaming.hs）；卡面 meta 写 "dreaming": X，核心登记时自动给它加「入梦」手牌能力。

python -I gen.py  →  这里的 manifest.json、text.json（卡图用 art/ 里的；POD_ART=<目录> 可以换别处的卡图拷进来）
游戏 1.0.1 自带的幻梦之力就是用这个生成器出的，manifest.json 和这里的一样。
"""
import json, os, re, shutil, sys
here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, here)
from common import code, tag
from logic import LOGIC, TEXT

ART_ZH = os.path.join(os.environ.get("POD_ART") or os.path.join(here, "art"), "")
# 输出到别处：POD_OUT=<目录>
out = os.environ.get("POD_OUT") or here
src = json.load(open(os.path.join(here, "cards-src.json"), encoding="utf-8"))["cards"]

CLASS = {"guardian": "Guardian", "seeker": "Seeker", "rogue": "Rogue", "mystic": "Mystic", "survivor": "Survivor", "neutral": "Neutral"}
CLASS_ZH = {"guardian": "守护者", "seeker": "探求者", "rogue": "流浪者", "mystic": "潜修者", "survivor": "生存者", "neutral": "中立"}
TYPE_ZH = {"asset": "支援", "event": "事件", "skill": "技能"}
SLOT = {"Hand": "HandSlot", "Ally": "AllySlot", "Arcane": "ArcaneSlot", "Accessory": "AccessorySlot", "Body": "BodySlot"}
SLOT_ZH = {"Hand": "手部", "Ally": "盟友", "Arcane": "法术", "Accessory": "配饰", "Body": "身体"}
USES = {"ammo": "Ammo", "secrets": "Secret", "charges": "Charge"}

def icons(c):
    out = []
    for k, t in (("willpower", "SkillWillpower"), ("intellect", "SkillIntellect"), ("combat", "SkillCombat"), ("agility", "SkillAgility")):
        out += [tag("SkillIcon", t)] * c.get("skill_" + k, 0)
    out += [tag("WildIcon")] * c.get("skill_wild", 0)
    return out

cards = []
for c in src:
    num = c["code"]
    if num == "73059":
        continue                     # 阿齐扎·斯蒂尔是官方卡，核心已实现，不进 mod 包
    typ = c["type_code"]
    traits = [t.strip() for t in c["real_traits"].split(".") if t.strip()]
    first_line = c["real_text"].split("\n")[0]
    d = {"cardTraits": traits, "skills": icons(c), "classSymbols": [CLASS[c["faction_code"]]], "level": c.get("xp", 0)}
    meta = {}
    if "cost" in c:
        d["cost"] = tag("StaticCost", c["cost"])
    if "dreaming" in c:
        meta["dreaming"] = c["dreaming"]
    if c.get("slot"):
        d["slots"] = [SLOT[s.strip()] for s in c["slot"].split(".") if s.strip()]
    if c.get("is_unique"):
        d["unique"] = True
    if c.get("permanent"):
        d["permanent"] = True
        d["keywords"] = [tag("Permanent")]
    if re.search(r"(^|\. )Fast\.", first_line):
        d["fastWindow"] = tag("AnyWindow")
    m = re.search(r"Uses \((\d+) (\w+)\)", first_line)
    if m:
        d["uses"] = {"type": USES[m.group(2)], "amount": tag("Fixed", int(m.group(1)))}
    for k in ("health", "sanity"):
        if k in c:
            meta[k] = c[k]
    if c["subname"] if "subname" in c else None:
        d["name"] = {"title": c["real_name"], "subtitle": c.get("real_subname")}
    extra = LOGIC.get(num, {})
    d.update(extra.pop("def", {}))
    meta.update(extra)
    card = {"code": code(num), "kind": "json", "type": typ, "name": c["real_name"], "def": d}
    if meta:
        card["meta"] = meta
    slot_en = ". ".join(s.strip() for s in c.get("slot", "").split(".") if s.strip())
    slot_zh = ". ".join(SLOT_ZH[s.strip()] for s in c.get("slot", "").split(".") if s.strip())
    common_face = {
        "code": code(num), "type_code": typ, "faction_code": c["faction_code"], "pack_code": "pod",
        "xp": c.get("xp", 0), "cost": c.get("cost"), "deck_limit": 1 if c.get("is_unique") and False else 2,
        "is_unique": bool(c.get("is_unique")), "permanent": bool(c.get("permanent")),
        "health": c.get("health"), "sanity": c.get("sanity"),
        **{k: v for k, v in c.items() if k.startswith("skill_")},
    }
    if "dreaming" in c:
        common_face["dreaming"] = c["dreaming"]
    card["catalog"] = {**common_face, "name": c["real_name"], "real_name": c["real_name"], "real_subname": c.get("real_subname"),
                       "text": c["real_text"], "traits": c["real_traits"], "real_slot": slot_en or None,
                       "quantity": 2, "exceptional": False, "encounter_code": None, "official": False}
    card["front"] = {**common_face, "name": c["name"], "real_name": c["real_name"], "subname": c.get("subname"), "real_subname": c.get("real_subname"),
                     "text": c["text"], "real_text": c["real_text"], "traits": c["traits"], "real_traits": c["real_traits"],
                     "flavor": c.get("flavor"), "real_flavor": c.get("real_flavor"),
                     "slot": slot_zh or None, "real_slot": slot_en or None,
                     "type_name": TYPE_ZH[typ], "faction_name": CLASS_ZH[c["faction_code"]],
                     "pack_name": "幻梦之力", "aliases": ["c" + code(num)]}   # 卡名、正文是官方中文（cards-src.json = 官方文本），不标「非官方翻译」
    card["front"] = {k: v for k, v in card["front"].items() if v is not None}
    card["catalog"] = {k: v for k, v in card["catalog"].items() if v is not None or k in ("cost", "encounter_code")}   # encounter_code 空值要留：没有它构筑会把入梦卡算进 30 张（12-17 夜修 2837c920）
    art = ART_ZH + num + ".webp"
    if os.path.exists(art):
        os.makedirs(os.path.join(out, "art"), exist_ok=True)
        dest = os.path.join(out, "art", num + ".webp")
        if os.path.abspath(art) != os.path.abspath(dest):
            shutil.copyfile(art, dest)
        card["art"] = "art/" + num + ".webp"
    cards.append(card)

manifest = {
    "id": "pod", "version": "0.3.2", "api": 2, "dev": False,
    # 也认的旧指纹（1.0.0 起包指纹只算规则内容；旧存档记的是旧算法的整包哈希）：0.2（从 zip 装的那版，规则和现在一样）
    "compatSha256": ["163e0f45d7f677925f5ae6b43fd87f046a8ed7d5c94f66c088fe9bcee047bf46",
                     # 补 encounter_code 之前的规则指纹（0.3.1 自带版、1.0.0 之前的开发版存档）
                     "rules-8f96fdda6fd63e2593e6052e5489766266dcfa6d1927dd689debec510b171f15",
                     # 0.3.1 zip 包（12-16 给作者侧载测试的那版）按旧算法的整包哈希
                     "61735ceba6f4d7bdc30dd9cb0da2139a46f601b45599995720457940196c1fbd",
                     # 0.3.1 自带版（1.0.0 候选包）：登船突击队加攻击行动、入梦打出去掉场上已有的同名唯一支援之前的规则指纹，
                     # 以及那个文件夹按旧算法的整包哈希（12-18 夜测 F2/F3）
                     "rules-431a6f2acdb90f3262bfc3af3d206fe3cfd51e3751b1c522ff14f88524058a9a",
                     "4410245e502a6d02b1d0425f7a6f63d345ef4d05c9dcd159834037317d0955b9",
                     # 0.3.2 第一版（只修了 F2/F3、还没修 F4 安宁之梦）的规则指纹：12-18 上午开发版存档
                     "rules-20264d295c1c17444bd4d1f502ac64b2632b407eeba04391b1b0118f16a887aa",
                     # 修完 F4、梦中顿悟还能找到无费用支援的那版（12-18 L2 之前）
                     "rules-c1398d4bfe63fbbdea4b8e5f721263fd6f63182cf51a6ba9a91e65438a6302d9",
                     # 1.0.0 自带版：卡名去掉方括号之前（只改了卡面文字，规则没变）
                     "rules-a6631983c9d38dea92ab846c37c07103a11923c4f946124bbc72345e48a802fb"],
    "name": {"zh": "幻梦之力（入梦卡）", "en": "Power of the Dreamlands (dreaming cards)"},
    "about": {"zh": "幻梦之力 27 张玩家卡，卡名和卡面文字用官方中文；用核心的 JSON 自定义卡语言写，入梦规则在核心里。入梦时算作打出，受“不能打出”的限制。可以如同在手牌中打出的卡牌也可以入梦。翻开时，支援进场，事件结算，都不算再次打出。",
              "en": "The 27 player cards of Power of the Dreamlands, written in the core's JSON card language; the dreaming rules live in the core. Card names and text use the official Chinese translation. A card is played when it begins dreaming, so play restrictions apply. Cards you may play as if they were in your hand can also begin dreaming. When revealed, an asset enters play or an event resolves without being played again."},
    "cards": cards,
}
os.makedirs(out, exist_ok=True)
json.dump(manifest, open(os.path.join(out, "manifest.json"), "w", encoding="utf-8", newline="\n"), ensure_ascii=False, indent=1)
json.dump(TEXT, open(os.path.join(out, "text.json"), "w", encoding="utf-8", newline="\n"), ensure_ascii=False, indent=1, sort_keys=True)
print(len(cards), "cards,", len(TEXT), "texts")
