// 不开游戏，直接问一张 mod 卡的脚本（api 1，JavaScript）。需要 Node.js 18 以上。
//
// 用法：node tools/selftest.mjs <包文件夹> <卡号> <事件号> [事实0,事实1,...]
// 例：  node tools/selftest.mjs examples/minimal-pack :myfirst:001 3 1,1
//       → [[3,3,1],[4,1,0]]
//
// 前导常量和 lib/card-lib.js 的顺序同游戏：前导常量 → 公用函数库（manifest 写了 "lib": true 时）→ 卡脚本。
// 这只是方便自查的近似环境（Node 的 vm，不是游戏里的 Jint）：语句上限、内存上限等以游戏为准，最终要在游戏里测。
import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";

const [dir, code, ev, factText = ""] = process.argv.slice(2);
if (!dir || !code || !ev) {
  console.error("用法：node tools/selftest.mjs <包文件夹> <卡号> <事件号> [事实0,事实1,...]");
  process.exit(2);
}
const manifest = JSON.parse(fs.readFileSync(path.join(dir, "manifest.json"), "utf8"));
const card = (manifest.cards || []).find(c => c.code === code);
if (!card || !card.script) {
  console.error(code + " 不在 manifest.json 里，或者没有 script");
  process.exit(2);
}
const prelude = `"use strict";
const EV = Object.freeze({ ENTER_PLAY: 1, ABILITIES: 2, MODIFIERS: 3, USE_ABILITY: 4, PASSED: 5 });
const FACT = Object.freeze({ ABILITY: 0, ARCANE_FILLED: 1, DECK_SIZE: 2 });
const OP = Object.freeze({ ADD_SLOT: 1, FIGHT_ABILITY: 2, SKILL_MOD: 3, DAMAGE_MOD: 4, BEGIN_FIGHT: 5, MAY_PLACE_TOP_AS_PROXY: 6 });
const SLOT = Object.freeze({ HAND: 1, ARCANE: 2, ACCESSORY: 3, BODY: 4, ALLY: 5, TAROT: 6 });
const SKILL = Object.freeze({ WILLPOWER: 1, INTELLECT: 2, COMBAT: 3, AGILITY: 4 });
Math.random = function () { throw new Error("Math.random is not allowed in mod cards: every machine must get the same result"); };
Date = undefined;
`;
const libFile = path.join(path.dirname(fileURLToPath(import.meta.url)), "..", "lib", "card-lib.js");
const lib = manifest.lib === true ? fs.readFileSync(libFile, "utf8") : "";
const source = prelude + "\n" + lib + "\n" + fs.readFileSync(path.join(dir, card.script), "utf8") + "\n;run;";
const facts = Array.from({ length: 8 }, (_, i) => Math.trunc(Number(factText.split(",")[i] || 0)));

// 每次调用都是新环境（同游戏：全局变量留不到下一次）
const run = vm.runInNewContext(source, {}, { filename: card.script, timeout: 1000 });
const out = run(Number(ev), facts);
const list = out == null ? [] : out;
if (!Array.isArray(list)) throw new Error("run() must return an array of [op, a, b]");
for (const c of list) {
  if (!Array.isArray(c) || c.length < 1 || c.length > 3) throw new Error("each command must be [op, a, b]");
  for (const x of c) if (!Number.isInteger(x)) throw new Error("commands must be whole numbers, got " + x);
}
console.log(JSON.stringify(list.map(c => [c[0], c[1] ?? 0, c[2] ?? 0])));
