#include "arkham_hybrid.h"

/* For a JSON investigator, pass {"taken":"$actionsTaken"}. The discount
 * is available while no action has been taken. AHJ1 is deterministic and
 * compact, so this single known object needs no general JSON parser. */
static int32_t ah_json_call(uint32_t slot, uint32_t mode, const char *args, uint32_t len) {
    static const char empty[] = "{\"taken\":[]}";
    if (mode != AH_MODIFIER) return 0;
    /* Slot 12 is the hooks-v3 example. Offer delegation to this investigator. */
    if (slot == 12)
        return AH_MODIFIER_JSON("[{\"tag\":\"CanTakeEncounterTestForOthers\"}]");
    if (slot != 10 && slot != 11) return 0;
    if (len != sizeof(empty) - 1) return AH_MODIFIER_JSON("[]");
    for (uint32_t i = 0; i < len; ++i)
        if (args[i] != empty[i]) return AH_MODIFIER_JSON("[]");
    /* Slot 11 is the hooks-v2 example. The investigator grants a waiver
     * to matching assets until the first action, without changing resources. */
    if (slot == 11)
        return AH_MODIFIER_JSON("[{\"tag\":\"WaiveAbilityCost\",\"contents\":[{\"tag\":\"AnyCard\"},\"base\",[\"exhaustSelf\"]]}]");
    return AH_MODIFIER_JSON("[{\"tag\":\"ReduceCostOf\",\"contents\":[{\"tag\":\"AnyCard\"},2]}]");
}
