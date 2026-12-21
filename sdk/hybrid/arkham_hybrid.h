/* AHJ1, dev only. Include in one .c file and implement ah_json_call below.
 * The UTF-8 args view lasts until the first write. Never retain it across calls. */
#ifndef ARKHAM_HYBRID_H
#define ARKHAM_HYBRID_H
#include <stdint.h>

enum { AH_STEP = 1, AH_MODIFIER = 2, AH_JSON_LIMIT = 65536, AH_HEADER = 12 };
static uint8_t ah_io[AH_HEADER + AH_JSON_LIMIT];

static int32_t ah_json_call(uint32_t slot, uint32_t mode, const char *args, uint32_t len);

/* Return the result of one of these helpers from ah_json_call. Use literals
 * or separate storage, since the result replaces the input in the ABI buffer. */
static inline int32_t ah_reply(const char *json, uint32_t n) {
    if (!json || !n || n > AH_JSON_LIMIT) return 0;
    for (uint32_t i = 0; i < n; ++i) ah_io[i] = (uint8_t)json[i];
    return (int32_t)n;
}
#define AH_REPLY(json) ah_reply("" json, sizeof("" json) - 1)
#define AH_PUSH_JSON(array) AH_REPLY("{\"pushJson\":" array "}")
#define AH_MODIFIER_JSON(array) AH_REPLY("{\"modifierJson\":" array "}")

static uint32_t ah_le32(const uint8_t *p) {
    return p[0] | ((uint32_t)p[1] << 8) | ((uint32_t)p[2] << 16) | ((uint32_t)p[3] << 24);
}

__attribute__((export_name("ah_buf"))) int32_t ah_buf(void) { return (int32_t)(intptr_t)ah_io; }
__attribute__((export_name("ah_cap"))) int32_t ah_cap(void) { return sizeof ah_io; }
__attribute__((export_name("ah_main"))) int32_t ah_main(int32_t len) {
    if (len < AH_HEADER + 2 || len > (int32_t)sizeof ah_io ||
        ah_io[0] != 'A' || ah_io[1] != 'H' || ah_io[2] != 'J' || ah_io[3] != '1') return 0;
    uint32_t slot = ah_le32(ah_io + 4), mode = ah_le32(ah_io + 8);
    if (slot > 65535 || (mode != AH_STEP && mode != AH_MODIFIER)) return 0;
    return ah_json_call(slot, mode, (const char *)ah_io + AH_HEADER, (uint32_t)len - AH_HEADER);
}
#endif
