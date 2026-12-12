/* Second-tier keystream generator brute: cheap LCG / xorshift / splitmix /
 * java-LCG families over the FULL uint32 seed space, byte-stream compare
 * against known keystream head ks[0:26):
 *   4a40481008474a4611140429317917541b415e2f22ee148d94f2
 * Each family tests a few output-byte mappings. Per-seed cost tiny -> full
 * space per family in seconds-to-minutes even single-threaded.
 */
#include <stdio.h>
#include <stdlib.h>
#include <stdint.h>

static const unsigned char T[26] = {
    0x4a,0x40,0x48,0x10,0x08,0x47,0x4a,0x46,0x11,0x14,0x04,0x29,0x31,
    0x79,0x17,0x54,0x1b,0x41,0x5e,0x2f,0x22,0xee,0x14,0x8d,0x94,0xf2};

/* streaming: family state advanced byte-by-byte, abort at first mismatch */
typedef struct { uint32_t s32; uint64_t s64; int warm; } st_t;

static void step_byte(int fam, int map, st_t *c, unsigned char *out) {
    switch (fam) {
    case 0: c->s32 = c->s32 * 214013u + 2531011u;
            *out = (map==0)?(unsigned char)(c->s32>>16):(map==1)?(unsigned char)(c->s32>>24):(unsigned char)c->s32; break;
    case 1: c->s32 = c->s32 * 1103515245u + 12345u;
            *out = (map==0)?(unsigned char)(c->s32>>16):(map==1)?(unsigned char)(c->s32/65536u):(unsigned char)(c->s32>>24); break;
    case 2: c->s32 = c->s32 * 1664525u + 1013904223u;
            *out = (map==0)?(unsigned char)(c->s32>>24):(map==1)?(unsigned char)(c->s32>>16):(unsigned char)c->s32; break;
    case 3: c->s32 = c->s32 * 22695477u + 1u;
            *out = (map==0)?(unsigned char)(c->s32>>16):(map==1)?(unsigned char)(c->s32>>24):(unsigned char)c->s32; break;
    case 4: c->s64 = (c->s64 * 0x5DEECE66DLL + 0xB) & ((1ULL<<48)-1);
            { uint32_t v = (uint32_t)(c->s64 >> 16);
              *out = (map==0)?(unsigned char)(v>>24):(map==1)?(unsigned char)v:(unsigned char)(c->s64>>40); } break;
    case 5: { uint32_t s = c->s32; s^=s<<13; s^=s>>17; s^=s<<5; c->s32 = s;
              *out = (map==0)?(unsigned char)(s>>24):(unsigned char)s; } break;
    case 6: { uint32_t z; c->s32 += 0x9E3779B9u; z = c->s32;
              z^=z>>16; z*=0x21F0AAADu; z^=z>>15; z*=0x735A2D97u; z^=z>>15;
              *out = (map==0)?(unsigned char)(z>>24):(unsigned char)z; } break;
    case 7: { uint64_t old = c->s64;
              c->s64 = old * 6364136223846793005ULL + 1442695040888963407ULL;
              { uint32_t x = (uint32_t)(((old>>18)^old)>>27), rot = (uint32_t)(old>>59);
                uint32_t v = (x>>rot)|(x<<((32-rot)&31));
                *out = (map==0)?(unsigned char)(v>>24):(unsigned char)v; } } break;
    }
}

static int try_seed(int fam, int map, uint32_t seed) {
    st_t c; unsigned char b;
    c.s32 = seed; c.warm = 0;
    if (fam == 4) c.s64 = (((uint64_t)(uint32_t)(seed ^ 0x5DEECE66u)) << 16 | 0xB) & ((1ULL<<48)-1);
    else if (fam == 7) c.s64 = (uint64_t)seed * 6364136223846793005ULL + 1442695040888963407ULL;
    else c.s64 = 0;
    if (fam == 5 && !seed) return 0;
    if (fam == 5) { for (int k = 0; k < 6; k++) { uint32_t s=c.s32; s^=s<<13; s^=s>>17; s^=s<<5; c.s32=s; } }
    for (int i = 0; i < 26; i++) {
        step_byte(fam, map, &c, &b);
        if (b != T[i]) return 0;
    }
    return 1;
}

int main(int argc, char **argv) {
    long long start = 0, end = 4294967296LL;
    if (argc >= 3) { start = atoll(argv[1]); end = atoll(argv[2]); }
    int fam0 = (argc >= 4) ? atoi(argv[3]) : 0;
    int fam1 = (argc >= 5) ? atoi(argv[4]) : fam0;
    long long checked = 0;
    for (long long si = start; si < end; si++) {
        uint32_t seed = (uint32_t)si;
        for (int fam = fam0; fam <= fam1; fam++)
            for (int map = 0; map < 3; map++)
                if (try_seed(fam, map, seed)) {
                    printf("HIT fam=%d map=%d seed=%u (0x%08x)\n", fam, map, seed, seed);
                    fflush(stdout);
                    return 0;
                }
        if ((++checked & 0x3FFFFFF) == 0) fprintf(stderr, "progress %lld\n", checked);
    }
    printf("NO HIT fam[%d-%d] range [%lld,%lld)\n", fam0, fam1, start, end);
    return 1;
}
