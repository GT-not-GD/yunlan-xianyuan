/* Brute-force System.Random (legacy Knuth subtractive, mono/IL2CPP flavor)
 * seed domain = full int32, target = known keystream head ks[0:26).
 * ks head (from crib, cross-sample verified):
 *   4a 40 48 10 08 47 4a 46 11 14 04 29 31 79 17 54
 *   1b 41 5e 2f 22 ee 14 8d 94 f2
 * Variant A: byte = (byte)(InternalSample()/MBIG * 256.0)
 * Variant B: byte = (byte)(InternalSample()/MBIG * 255.0)
 * Parallel over seed ranges via OpenMP if available, else single-thread loop.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define MBIG 2147483647
#define MSEED 161803398

static const unsigned char TARGET[26] = {
    0x4a,0x40,0x48,0x10,0x08,0x47,0x4a,0x46,0x11,0x14,0x04,0x29,0x31,
    0x79,0x17,0x54,0x1b,0x41,0x5e,0x2f,0x22,0xee,0x14,0x8d,0x94,0xf2};

static void rnd_init(int seed, int *sa) {
    int subtraction = (seed == (int)0x80000000) ? MBIG : abs(seed);
    int mj = MSEED - subtraction;
    if (mj < 0) mj += MBIG;
    sa[55] = mj;
    int mk = 1;
    for (int i = 1; i < 55; i++) {
        int ii = (21 * i) % 55;
        sa[ii] = mk;
        mk = mj - mk;
        if (mk < 0) mk += MBIG;
        mj = sa[ii];
    }
    for (int k = 1; k < 5; k++)
        for (int i = 1; i < 56; i++) {
            sa[i] -= sa[1 + (i + 30) % 55];
            if (sa[i] < 0) sa[i] += MBIG;
        }
}

static int rnd_sample(int *sa, int *inext, int *inextp) {
    (*inext)++;
    if (*inext >= 56) *inext = 1;
    (*inextp)++;
    if (*inextp >= 56) *inextp = 1;
    int ret = sa[*inext] - sa[*inextp];
    if (ret == MBIG) ret--;
    if (ret < 0) ret += MBIG;
    sa[*inext] = ret;
    return ret;
}

int main(int argc, char **argv) {
    long long start = 0, end = 4294967296LL; /* full unsigned32 view of int32 seeds */
    if (argc >= 3) { start = atoll(argv[1]); end = atoll(argv[2]); }
    int variant = (argc >= 4) ? atoi(argv[3]) : 1; /* 1=B(255), 2=A(256) */

    int sa[56];
    unsigned char buf[26];
    long long checked = 0;

    for (long long s = start; s < end; s++) {
        int seed = (int)(unsigned int)s;
        rnd_init(seed, sa);
        int inext = 0, inextp = 21;
        int ok = 1;
        for (int i = 0; i < 26; i++) {
            int is = rnd_sample(sa, &inext, &inextp);
            unsigned char b;
            if (variant == 1) b = (unsigned char)((double)is / MBIG * 255.0);
            else if (variant == 2) b = (unsigned char)((double)is / MBIG * 256.0);
            else if (variant == 3) b = (unsigned char)(is & 0xff);
            else if (variant == 4) b = (unsigned char)((is >> 8) & 0xff);
            else b = (unsigned char)(is >> 24);
            buf[i] = b;
            if (b != TARGET[i]) { ok = 0; break; }
        }
        checked++;
        if (ok) {
            /* full verify (all26 matched by construction) */
            printf("HIT seed=%d (0x%08x) variant=%d\n", seed, (unsigned)seed, variant);
            fflush(stdout);
            return 0;
        }
        if ((checked & 0xFFFFFF) == 0) {
            fprintf(stderr, "progress %lld/%lld\n", checked, end - start);
            fflush(stderr);
        }
    }
    printf("NO HIT range [%lld,%lld) variant=%d\n", start, end, variant);
    return 1;
}
