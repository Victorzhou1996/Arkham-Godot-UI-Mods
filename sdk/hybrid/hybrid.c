#include "arkham_hybrid.h"

#define GAIN(n) "{\"tag\":\"TakeResources\",\"contents\":[\"$iid\"," #n ",\"$source\",false]}"
#define COMBAT "{\"tag\":\"SkillModifier\",\"skillType\":\"SkillCombat\",\"value\":1}"

/* This example accepts only the exact canonical argument objects below.
 * Use a JSON parser for arbitrary inputs. args is not NUL terminated. */
static int equals(const char *args, uint32_t len, const char *literal) {
    for (uint32_t i = 0; i < len; ++i)
        if (!literal[i] || args[i] != literal[i]) return 0;
    return literal[len] == 0;
}

static int32_t ah_json_call(uint32_t slot, uint32_t mode, const char *args, uint32_t len) {
    if (mode == AH_STEP && slot == 1) {
        if (equals(args, len, "{\"amount\":2}")) return AH_PUSH_JSON("[" GAIN(2) "]");
        if (equals(args, len, "{\"amount\":1}")) return AH_PUSH_JSON("[" GAIN(1) "]");
    }
    if (mode == AH_MODIFIER && slot == 2 && equals(args, len, "{}"))
        return AH_MODIFIER_JSON("[" COMBAT "]");

#ifdef AH_TEST_ERRORS
    /* Negative fixtures for the core integration test only. */
    switch (slot) {
        case 90: return AH_REPLY("{\"pushJson\":[],\"modifierJson\":[]}");
        case 91: return AH_PUSH_JSON("[" GAIN(2) ",{\"tag\":\"BadMessage\"}]");
        case 92: return AH_MODIFIER_JSON("[" COMBAT ",{\"tag\":\"BadModifier\"}]");
        case 93: return AH_REPLY("!");
        case 94: return mode == AH_STEP ? AH_MODIFIER_JSON("[]") : AH_PUSH_JSON("[]");
#define TWICE(x) x "," x
#define EIGHT(x) TWICE(TWICE(TWICE(x)))
        case 95: return AH_PUSH_JSON("[" EIGHT(EIGHT(GAIN(2))) "," GAIN(2) "]");
        case 96:
            for (int32_t i = AH_PUSH_JSON("[]"); i <= AH_JSON_LIMIT; ++i) ah_io[i] = ' ';
            return AH_JSON_LIMIT + 1;
    }
#endif
    return AH_REPLY("{\"error\":\"unknown slot, mode or arguments\"}");
}
