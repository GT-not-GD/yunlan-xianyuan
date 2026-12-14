#include <stdio.h>
#include <stdint.h>
#include <string.h>
#include <stdlib.h>

static uint8_t KS[1265];
#define N 624
#define M 397
#define MATRIX_A 0x9908B0DFu
#define UPPER 0x80000000u
#define LOWER 0x7FFFFFFFu

static inline uint32_t temper(uint32_t y) {
    y ^= (y >> 11);
    y ^= (y << 7) & 0x9D2C5680u;
    y ^= (y << 15) & 0xEFC60000u;
    y ^= (y >> 18);
    return y;
}

int main(int argc, char **argv) {
    FILE *f = fopen("/home/user/yunlan-xianyuan/research/ks_fat.bin", "rb");
    if (!f || fread(KS, 1, 1265, f) != 1265) { printf("ks read fail\n"); return 1; }
    fclose(f);
    uint32_t t0le = KS[0] | (KS[1] << 8) | (KS[2] << 16) | (KS[3] << 24);
    uint32_t t0be = KS[3] | (KS[2] << 8) | (KS[1] << 16) | (KS[0] << 24);
    long long hits = 0;
    int found = 0;
    #pragma omp parallel
    {
        uint32_t mt[N];
        #pragma omp for schedule(static, 1 << 16)
        for (long long seed = 0; seed <= 2147483647LL; seed++) {
            if (found) continue;
            mt[0] = (uint32_t)seed;
            for (int i = 1; i < N; i++)
                mt[i] = (1812433253u * (mt[i-1] ^ (mt[i-1] >> 30)) + (uint32_t)i);
            for (int i = 0; i < N; i++) {
                uint32_t x = (mt[i] & UPPER) | (mt[(i+1) % N] & LOWER);
                uint32_t xa = x >> 1;
                if (x & 1) xa ^= MATRIX_A;
                mt[i] = mt[(i+M) % N] ^ xa;
            }
            uint32_t o0 = temper(mt[0]);
            int mode = -1;
            if (o0 == t0le) mode = 0;         /* LE bytes */
            else if (o0 == t0be) mode = 1;    /* BE bytes */
            if (mode < 0) continue;
            /* output index 101 -> positions 404..407 */
            uint32_t o101 = o0;
            for (int i = 1; i <= 101; i++) o101 = temper(mt[i]);
            uint8_t b[4];
            if (mode == 0) { b[0]=o101&0xFF; b[1]=(o101>>8)&0xFF; b[2]=(o101>>16)&0xFF; b[3]=(o101>>24)&0xFF; }
            else { b[0]=(o101>>24)&0xFF; b[1]=(o101>>16)&0xFF; b[2]=(o101>>8)&0xFF; b[3]=o101&0xFF; }
            int ok = 1;
            for (int j = 0; j < 4; j++) if (b[j] != KS[404+j]) { ok = 0; break; }
            if (!ok) continue;
            for (int i = 102; ok && i < 200; i++) {
                uint32_t o = temper(mt[i]);
                uint8_t c[4];
                if (mode == 0) { c[0]=o&0xFF; c[1]=(o>>8)&0xFF; c[2]=(o>>16)&0xFF; c[3]=(o>>24)&0xFF; }
                else { c[0]=(o>>24)&0xFF; c[1]=(o>>16)&0xFF; c[2]=(o>>8)&0xFF; c[3]=o&0xFF; }
                for (int j = 0; j < 4; j++) if (c[j] != KS[404 + (i-101)*4 + j]) { ok = 0; break; }
            }
            if (ok) {
                #pragma omp critical
                { hits++; printf("HIT MT seed=%d mode=%d\n", (int)seed, mode); fflush(stdout); found = 1; }
            }
        }
    }
    printf("done hits=%lld\n", hits);
    return 0;
}
