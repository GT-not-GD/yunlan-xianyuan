#include <stdio.h>
#include <stdint.h>
#include <string.h>
#include <stdlib.h>

#define MBIG 2147483647u
#define MSEED 161803398u

static uint8_t KS[1265];
static uint8_t target0[8];
static uint8_t target402[8];

static inline int isample(uint32_t *SA, int *inext, int *inextp) {
    int locINext = *inext + 1; if (locINext >= 56) locINext = 1;
    int locINextp = *inextp + 1; if (locINextp >= 56) locINextp = 1;
    int retVal = (int)SA[locINext] - (int)SA[locINextp];
    if (retVal == (int)MBIG) retVal--;
    if (retVal < 0) retVal += (int)MBIG;
    SA[locINext] = (uint32_t)retVal;
    *inext = locINext; *inextp = locINextp;
    return retVal;
}

static inline void rinit(uint32_t *SA, int *inext, int *inextp, int seed) {
    int subtraction = (seed == (int)0x80000000) ? (int)MBIG : (seed < 0 ? -seed : seed);
    int mj = (int)MSEED - subtraction;
    SA[55] = (uint32_t)mj;
    int mk = 1;
    for (int i = 1; i < 55; i++) {
        int ii = (21 * i) % 55;
        SA[ii] = (uint32_t)mk;
        mk = mj - mk;
        if (mk < 0) mk += (int)MBIG;
        mj = (int)SA[ii];
    }
    for (int k = 1; k < 5; k++)
        for (int i = 1; i < 56; i++) {
            int v = (int)SA[i] - (int)SA[1 + (i + 30) % 55];
            if (v < 0) v += (int)MBIG;
            SA[i] = (uint32_t)v;
        }
    *inext = 0; *inextp = 21;
}

int main(int argc, char **argv) {
    FILE *f = fopen("/home/user/yunlan-xianyuan/research/ks_fat.bin", "rb");
    if (!f || fread(KS, 1, 1265, f) != 1265) { printf("ks read fail\n"); return 1; }
    fclose(f);
    memcpy(target0, KS, 8);
    memcpy(target402, KS + 402, 8);

    int skip = (argc > 1) ? atoi(argv[1]) : 0;
    int vmask = (argc > 2) ? (int)strtol(argv[2], NULL, 0) : 0xF;
    if (vmask <= 0 || vmask > 0x1F) vmask = 0x1F;

    long long hits = 0;
    int found = 0;

    #pragma omp parallel
    {
        uint32_t SA[56];
        int inext, inextp;
        #pragma omp for schedule(static, 1<<20)
        for (long long seed = 0; seed <= 2147483647LL; seed++) {
            if (found) continue;
            rinit(SA, &inext, &inextp, (int)seed);
            for (int i = 0; i < skip; i++) isample(SA, &inext, &inextp);

            int v0 = isample(SA, &inext, &inextp);
            uint8_t b0_16 = (uint8_t)(v0 >> 16), b0_0 = (uint8_t)v0;
            uint8_t b0_24 = (uint8_t)(v0 >> 24), b0_8 = (uint8_t)(v0 >> 8);
            uint8_t b0_nb = (uint8_t)(((uint64_t)(uint32_t)v0 << 8) / MBIG);
            int pick = 0;
            if ((vmask & 1) && b0_16 == target0[0]) pick |= 1;
            if ((vmask & 2) && b0_0 == target0[0]) pick |= 2;
            if ((vmask & 4) && b0_24 == target0[0]) pick |= 4;
            if ((vmask & 8) && b0_8 == target0[0]) pick |= 8;
            if ((vmask & 16) && b0_nb == target0[0]) pick |= 16;
            if (!pick) continue;

            int ok = 1;
            for (int i = 1; i < 8 && ok; i++) {
                int v = isample(SA, &inext, &inextp);
                int good = 0;
                if ((pick & 1) && (uint8_t)(v >> 16) == target0[i]) good = 1;
                if ((pick & 2) && (uint8_t)v == target0[i]) good = 1;
                if ((pick & 4) && (uint8_t)(v >> 24) == target0[i]) good = 1;
                if ((pick & 8) && (uint8_t)(v >> 8) == target0[i]) good = 1;
                if ((pick & 16) && (uint8_t)(((uint64_t)(uint32_t)v << 8) / MBIG) == target0[i]) good = 1;
                if (!good) ok = 0;
            }
            if (!ok) continue;

            for (int i = 8; i < 402; i++) isample(SA, &inext, &inextp);
            ok = 1;
            for (int i = 0; i < 8 && ok; i++) {
                int v = isample(SA, &inext, &inextp);
                uint8_t b = 0;
                int got = 0;
                if ((pick & 1) && (uint8_t)(v >> 16) == target402[i]) got = 1;
                if ((pick & 2) && (uint8_t)v == target402[i]) got = 1;
                if ((pick & 4) && (uint8_t)(v >> 24) == target402[i]) got = 1;
                if ((pick & 8) && (uint8_t)(v >> 8) == target402[i]) got = 1;
                if ((pick & 16) && (uint8_t)(((uint64_t)(uint32_t)v << 8) / MBIG) == target402[i]) got = 1;
                if (!got) ok = 0;
            }
            if (ok) {
                #pragma omp critical
                {
                    hits++;
                    printf("HIT seed=%d skip=%d pick=%d\n", (int)seed, skip, pick);
                    fflush(stdout);
                    found = 1;
                }
            }
        }
    }
    printf("done skip=%d mask=0x%x hits=%lld\n", skip, vmask, hits);
    return hits ? 0 : 2;
}
