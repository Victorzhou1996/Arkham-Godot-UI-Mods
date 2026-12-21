// ABI checks only. Run the core integration test separately.
import assert from "node:assert/strict";
import {readFileSync} from "node:fs";
import {join} from "node:path";

const read = file => readFileSync(join(process.argv[2], file));
const pack = JSON.parse(read("manifest.json"));
const meta = pack.cards[0].meta;
function load(file) {
    const mod = new WebAssembly.Module(read(file));
    assert.deepEqual(WebAssembly.Module.imports(mod), []);
    const {memory, ah_buf, ah_cap, ah_main} = new WebAssembly.Instance(mod).exports;
    assert.equal(ah_cap(), 65536 + 12);
    const buf = Buffer.from(memory.buffer, ah_buf(), ah_cap());
    return ({slot, args = {}}, mode, magic = "AHJ1", size) => {
        buf.write(magic);
        buf.writeUInt32LE(slot, 4);
        buf.writeUInt32LE(mode, 8);
        const n = buf.write(JSON.stringify(args), 12);
        const len = ah_main(size ?? (12 + n));
        assert.ok(len >= 0 && len <= buf.length);
        return buf.toString("utf8", 0, len);
    };
}
const call = load(pack.wasm);
const gain = amount => ({tag: "TakeResources", contents: ["$iid", amount, "$source", false]});
const combat = {tag: "SkillModifier", skillType: "SkillCombat", value: 1};
const step = meta._abilities[0].steps[0].wasmCall;
const mod = meta._modifiers[0].wasmCall;
for (let i = 0; i < 3; ++i) {
    assert.deepEqual(JSON.parse(call(step, 1)), {pushJson: [gain(2)]});
    assert.deepEqual(JSON.parse(call(mod, 2)), {modifierJson: [combat]});
    assert.deepEqual(JSON.parse(call({slot: 1, args: {amount: 1}}, 1)), {pushJson: [gain(1)]});
}
assert.equal(call(step, 1, "AHJ0"), "");
assert.equal(call(step, 0), "");
assert.equal(call({slot: 65536}, 1), "");
assert.equal(call(step, 1, "AHJ1", 11), "");
assert.equal(call(step, 1, "AHJ1", 65549), "");
for (let slot = 90; slot <= 96; slot++) assert.ok(JSON.parse(call({slot}, 1)).error);
const bad = load("hybrid-errors.wasm");
assert.deepEqual(JSON.parse(bad({slot: 90}, 1)), {pushJson: [], modifierJson: []});
assert.deepEqual(JSON.parse(bad({slot: 91}, 1)).pushJson, [gain(2), {tag: "BadMessage"}]);
assert.deepEqual(JSON.parse(bad({slot: 92}, 2)).modifierJson, [combat, {tag: "BadModifier"}]);
assert.throws(() => JSON.parse(bad({slot: 93}, 1)), SyntaxError);
assert.deepEqual(JSON.parse(bad({slot: 94}, 1)), {modifierJson: []});
assert.deepEqual(JSON.parse(bad({slot: 94}, 2)), {pushJson: []});
assert.equal(JSON.parse(bad({slot: 95}, 1)).pushJson.length, 65);
assert.equal(bad({slot: 96}, 1).length, 65537);
console.log("AHJ1 SDK PASS: imports, capacity, repeat calls, args, frame bounds, slots 90-96");
