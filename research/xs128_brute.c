#include <stdio.h>
#include <stdint.h>
#include <string.h>
#include <stdlib.h>

#define MT 1812433253u
#define MBIG 2147483647u

static uint8_t KS[1265];
static uint8_t t0[8], t402[8], t404[8];

static inline uint32_t xs_next(uint32_t *s) {
    uint32_t t = s[0] ^ (s[0] << 11);
    s[0] = s[1]; s[1] = s[2]; s[2] = s[3];
    s[3] = s[3] ^ (s[3] >> 19) ^ t ^ (t >> 8);
    return s[3];
}

int main(int argc, char **argv) {
    FILE *f = fopen("/home/user/yunlan-xianyuan/research/ks_fat.bin", "rb");
    if (!f || fread(KS, 1, 1265, f) != 1265) { printf("ks read fail\n"); return 1; }
    fclose(f);
    memcpy(t0, KS, 8);
    memcpy(t402, KS + 402, 8);
    memcpy(t404, KS + 404, 8);
    int skip = (argc > 1) ? atoi(argv[1]) : 0;
    long long hits = 0;
    int found = 0;

    #pragma omp parallel
    {
        uint32_t s[4];
        #pragma omp for schedule(static, 1<<20)
        for (long long seed = 0; seed <= 2147483647LL; seed++) {
            if (found) continue;
            uint32_t x = (uint32_t)seed;
            uint32_t y = MT * x + 1u;
            uint32_t z = MT * y + 1u;
            uint32_t w = MT * z + 1u;
            s[0] = x; s[1] = y; s[2] = z; s[3] = w;
            uint32_t outs[8];
            for (int i = 0; i < skip + 8; i++) {
                uint32_t v = xs_next(s);
                if (i >= skip) outs[i - skip] = v;
            }
            /* family A: same byte position across consecutive outputs */
            for (int sh = 0; sh < 4; sh++) {
                if ((uint8_t)(outs[0] >> (sh * 8)) != t0[0]) continue;
                int ok = 1;
                for (int i = 1; i < 8; i++)
                    if ((uint8_t)(outs[i] >> (sh * 8)) != t0[i]) { ok = 0; break; }
                if (!ok) continue;
                /* advance to position 402: outputs 402-skip-8 more (stride 1) */
                for (int i = 0; i < 402 - skip - 8; i++) xs_next(s);
                uint32_t o2[8];
                for (int i = 0; i < 8; i++) o2[i] = xs_next(s);
                ok = 1;
                for (int i = 0; i < 8; i++)
                    if ((uint8_t)(o2[i] >> (sh * 8)) != t402[i]) { ok = 0; break; }
                if (ok) {
                    #pragma omp critical
                    { hits++; printf("HIT A seed=%d skip=%d sh=%d\n", (int)seed, skip, sh); fflush(stdout); found = 1; }
                }
            }
            /* family D: bytes of (w % MBIG) */
            for (int sh = 0; sh < 4; sh++) {
                if ((uint8_t)(outs[0] % MBIG >> (sh * 8)) != t0[0]) continue;
                int ok = 1;
                for (int i = 1; i < 8; i++)
                    if ((uint8_t)(outs[i] % MBIG >> (sh * 8)) != t0[i]) { ok = 0; break; }
                if (!ok) continue;
                for (int i = 0; i < 402 - skip - 8; i++) xs_next(s);
                uint32_t o2[8];
                for (int i = 0; i < 8; i++) o2[i] = xs_next(s);
                ok = 1;
                for (int i = 0; i < 8; i++)
                    if ((uint8_t)(o2[i] % MBIG >> (sh * 8)) != t402[i]) { ok = 0; break; }
                if (ok) {
                    #pragma omp critical
                    { hits++; printf("HIT D seed=%d skip=%d sh=%d\n", (int)seed, skip, sh); fflush(stdout); found = 1; }
                }
            }
            /* family B/C: interleaved bytes of 2 outputs -> 8 ks bytes */
            uint32_t a = outs[0], b = outs[1];
            uint8_t be[8] = { a>>24, a>>16, a>>8, a, b>>24, b>>16, b>>8, b };
            uint8_t le[8] = { a, a>>8, a>>16, a>>24, b, b>>8, b>>16, b>>24 };
            for (int fam = 0; fam < 2; fam++) {
                uint8_t *cand = fam ? le : be;
                if (memcmp(cand, t0, 8) != 0) continue;
                /* advance: positions 8..402 -> outputs (402/4 - 2) more for stride4 */
                int need = 404 / 4 - 2;
                for (int i = 0; i < need; i++) xs_next(s);
                uint32_t c = xs_next(s), d = xs_next(s);
                uint8_t seg[8];
                if (fam) { /* le */
                    uint8_t tmp[8] = { c, c>>8, c>>16, c>>24, d, d>>8, d>>16, d>>24 };
                    memcpy(seg, tmp, 8);
                } else {
                    uint8_t tmp[8] = { c>>24, c>>16, c>>8, c, d>>24, d>>16, d>>8, d };
                    memcpy(seg, tmp, 8);
                }
                if (memcmp(seg, t404, 8) == 0) {
                    #pragma omp critical
                    { hits++; printf("HIT %s seed=%d skip=%d\n", fam?"LE":"BE", (int)seed, skip); fflush(stdout); found = 1; }
                }
            }
        }
    }
    printf("done skip=%d hits=%lld\n", skip, hits);
    return hits ? 0 : 2;
}
