/* v6 keystream fingerprint suite -4-point oracle
 * oracle: off0:26, off33:49, off66:75, off1240:1265
 * gcc -O2 -o /tmp/v6 research/v6_fingerprint.c && /tmp/v6
 */
#include <stdio.h>
#include <stdint.h>
#include <string.h>
#include <stdlib.h>

static const uint8_t KS0[26] = {
 0x4a,0x40,0x48,0x10,0x08,0x47,0x4a,0x46,0x11,0x14,0x04,0x29,0x31,0x79,0x17,0x54,
 0x1b,0x41,0x5e,0x2f,0x22,0xee,0x14,0x8d,0x94,0xf2};
static const uint8_t KS33[16] = {
 0xe2,0x73,0x45,0xdf,0x35,0xdb,0xff,0xc4,0xce,0x29,0xde,0x2d,0x03,0x12,0x8f,0xa0};
static const uint8_t KS66[9]  = {0xca,0x6c,0x06,0x14,0x02,0xfd,0xa2,0x5d,0x44};
static const uint8_t KSTAIL[25] = {
 0x74,0x72,0xc1,0xc4,0xa1,0xd8,0xee,0xcf,0xfa,0xd2,0xcc,0xfd,0xa1,0xc7,0x6d,0x41,
 0x65,0xd7,0xf1,0xcc,0xce,0xd4,0x95,0x6c,0xd6};

/* generate up to1265 bytes into buf via callback-style: we inline per-gen */

typedef void (*gen_fn)(uint8_t *out, int n, uint64_t seed);

/* --- xorshift32 --- */
static void gen_xs32(uint8_t *out, int n, uint64_t seed){
 uint32_t s = (uint32_t)seed; if(!s) s=0x9e3779b9;
 for(int i=0;i<n;i++){ s^=s<<13; s^=s>>17; s^=s<<5; out[i]=(uint8_t)(s>>24); }
}
/* xorshift32 LE bytes */
static void gen_xs32le(uint8_t *out, int n, uint64_t seed){
 uint32_t s = (uint32_t)seed; if(!s) s=0x9e3779b9;
 for(int i=0;i<n;i++){ s^=s<<13; s^=s>>17; s^=s<<5;
   if((i&3)==0){ uint32_t v=s; out[i]=v&0xff; if(i+1<n)out[i+1]=(v>>8)&0xff; if(i+2<n)out[i+2]=(v>>16)&0xff; if(i+3<n)out[i+3]=(v>>24)&0xff; i+=3; }
 }
}
/* xorshift64 */
static void gen_xs64(uint8_t *out, int n, uint64_t seed){
 uint64_t s = seed?seed:0x9e3779b97f4a7c15ULL;
 for(int i=0;i<n;i++){ s^=s<<13; s^=s>>7; s^=s<<17; out[i]=(uint8_t)(s>>56); }
}
/* splitmix64 */
static void gen_sm64(uint8_t *out, int n, uint64_t seed){
 uint64_t s = seed;
 for(int i=0;i<n;i++){ s+=0x9e3779b97f4a7c15ULL; uint64_t z=s;
   z=(z^(z>>30))*0xbf58476d1ce4e5b9ULL; z=(z^(z>>27))*0x94d049bb133111ebULL; z^=z>>31;
   out[i]=(uint8_t)(z>>56); }
}
/* mulberry32 */
static void gen_mul32(uint8_t *out, int n, uint64_t seed){
 uint32_t s=(uint32_t)seed;
 for(int i=0;i<n;i++){ s+=0x6d2b79f5; uint32_t z=s; z=(z^(z>>15))*(z|1); z^=z+((z^(z>>7))*(z|61)); out[i]=(uint8_t)(z>>16); }
}
/* pcg32 */
static void gen_pcg32(uint8_t *out, int n, uint64_t seed){
 uint64_t st=seed+0x853c49e6748fea9bULL; uint64_t inc=0xda3e39cb94b95bdbULL;
 int i=0;
 while(i<n){ uint64_t old=st; st=old*6364136223846793005ULL+inc;
   uint32_t x=(uint32_t)(((old>>18)^old)>>27); int rot=(old>>59)&31;
   x=(x>>rot)|(x<<((32-rot)&31));
   out[i++]=(uint8_t)x; if(i<n)out[i++]=(uint8_t)(x>>8); if(i<n)out[i++]=(uint8_t)(x>>16); if(i<n)out[i++]=(uint8_t)(x>>24); }
}
/* LCG MSVC-like bytes */
static void gen_lcg_msvc(uint8_t *out, int n, uint64_t seed){
 uint32_t s=(uint32_t)seed;
 for(int i=0;i<n;i++){ s=s*214013u+2531011u; out[i]=(uint8_t)(s>>16); }
}
/* glibc LCG */
static void gen_lcg_glibc(uint8_t *out, int n, uint64_t seed){
 uint32_t s=(uint32_t)seed;
 for(int i=0;i<n;i++){ s=s*1103515245u+12345u; out[i]=(uint8_t)(s>>16); }
}
/* java LCG (LCG fam covered? cheap to include) */
static void gen_lcg_java(uint8_t *out, int n, uint64_t seed){
 uint64_t s=(uint64_t)seed;
 for(int i=0;i<n;i++){ s=(s*0x5DEECE66DULL+0xBULL)&((1ULL<<48)-1); out[i]=(uint8_t)(s>>40); }
}
/* FNV-1a32 chain: h=fnv(seed bytes); per output: h=fnv(h||counter) take bytes */
static uint32_t fnv1a(const uint8_t *p, int n, uint32_t h){
 for(int i=0;i<n;i++){ h^=p[i]; h*=0x01000193u; } return h;
}
static void gen_fnvchain(uint8_t *out, int n, uint64_t seed){
 uint32_t h=0x811c9dc5u;
 uint8_t sb[8]; for(int i=0;i<8;i++) sb[i]=(uint8_t)(seed>>(8*i));
 h=fnv1a(sb,8,h);
 int i=0;
 while(i<n){ uint8_t c[4]={0,0,0,0}; /* counter LE */
   uint32_t cc=(uint32_t)(i>>2);
   c[0]=cc&0xff;c[1]=(cc>>8)&0xff;c[2]=(cc>>16)&0xff;c[3]=(cc>>24)&0xff;
   uint32_t v=fnv1a(c,4,h);
   for(int b=0;b<4&&i<n;b++) out[i++]=(uint8_t)(v>>(8*b)); }
}
/* md5-less: sha1/sha256 not in C here - skip in C, python handles */

/* RC4 */
static void rc4(const uint8_t *key, int klen, uint8_t *out, int n){
 uint8_t S[256]; for(int i=0;i<256;i++)S[i]=i;
 int j=0; for(int i=0;i<256;i++){ j=(j+S[i]+key[i%klen])&255; uint8_t t=S[i];S[i]=S[j];S[j]=t; }
 int i=0; j=0;
 for(int k=0;k<n;k++){ i=(i+1)&255; j=(j+S[i])&255; uint8_t t=S[i];S[i]=S[j];S[j]=t; out[k]=S[(S[i]+S[j])&255]; }
}

static int check(const uint8_t *b){
 if(memcmp(b, KS0, 26)) return 0;
 if(memcmp(b+33, KS33, 16)) return 0;
 if(memcmp(b+66, KS66, 9)) return 0;
 if(memcmp(b+1240, KSTAIL, 25)) return 0;
 return 1;
}
static int check3(const uint8_t *b){ /* first3 points only (pre-tail) */
 if(memcmp(b, KS0, 26)) return 0;
 if(memcmp(b+33, KS33, 16)) return 0;
 if(memcmp(b+66, KS66, 9)) return 0;
 return 1;
}

static uint8_t buf[1265];

int main(void){
 gen_fn gen[] = {gen_xs32, gen_xs32le, gen_xs64, gen_sm64, gen_mul32, gen_pcg32, gen_lcg_msvc, gen_lcg_glibc, gen_lcg_java};
 const char *gn[] = {"xs32","xs32le","xs64","sm64","mul32","pcg32","lcgmsvc","lcgglibc","lcgjava"};
 int ng = sizeof(gen)/sizeof(gen[0]);

 /* derived seeds + small ranges */
 uint64_t extra[64]; int ne=0;
 extra[ne++]=0; extra[ne++]=1; extra[ne++]=0x811c9dc5u; extra[ne++]=0x01000193u;
 extra[ne++]=0x9e3779b9u; extra[ne++]=0xdeadbeefu; extra[ne++]=0x12345678u;
 extra[ne++]=0xffffffffu; extra[ne++]=2021; extra[ne++]=2026;
 /* magic as ints */
 const char *magic="1b8bg-/%ePe]P[-/921CG";
 uint32_t m1=0; for(int i=0;i<4;i++) m1=(m1<<8)|magic[i];
 uint32_t m2=0; for(int i=0;i<4;i++) m2=(m2<<8)|magic[5+i];
 extra[ne++]=m1; extra[ne++]=m2;
 uint32_t h=0x811c9dc5u; for(int i=0;magic[i];i++){ h^=(uint8_t)magic[i]; h*=0x01000193u; }
 extra[ne++]=h;

 long long tested=0;
 for(int g=0; g<ng; g++){
   /* small seeds */
   for(uint64_t s=0; s<2000000ULL; s++){
     gen[g](buf,1265,s); tested++;
     if(check(buf)){ printf("HIT %s seed=%llu\n", gn[g], (unsigned long long)s); return 0; }
   }
   for(int i=0;i<ne;i++){ gen[g](buf,1265,extra[i]); tested++;
     if(check(buf)){ printf("HIT %s extra=%llu\n", gn[g],(unsigned long long)extra[i]); return 0; } }
   fprintf(stderr,"done %s tested=%lld\n", gn[g], tested);
 }

 /* RC4 key candidates */
 const char *keys[] = {
   "1b8bg-/%ePe]P[-/921CG", "1b8bg-/%ePe]P[-/921CG\x00", "ModExportData", "ModExportData.cache",
   "Fatury", "YunLan", "鬼谷八荒", "TaleofImmortal", "melonloader", "MelonLoader",
   "811c9dc5", "YG8H", "MOD_", "mod", "cache", "EncryptTool", "password", "123456",
   "Fatury cache", "ProjectData", "soleID", "gg8h", "GG8H", "guihu", "八荒"};
 for(unsigned k=0;k<sizeof(keys)/sizeof(keys[0]);k++){
   int kl=strlen(keys[k]);
   if(!kl) continue;
   rc4((const uint8_t*)keys[k], kl, buf, 1265); tested++;
   if(check(buf)){ printf("HIT rc4 key='%s'\n", keys[k]); return 0; }
 }
 /* rc4 with magic raw21 */
 rc4((const uint8_t*)magic,21,buf,1265); if(check(buf)){printf("HIT rc4 magic21\n");return 0;}

 /* fnv chain with string seeds */
 for(unsigned k=0;k<sizeof(keys)/sizeof(keys[0]);k++){
   uint64_t sd=0x811c9dc5u; const char*kk=keys[k];
   for(int i=0;kk[i];i++){ sd^=(uint8_t)kk[i]; sd*=0x01000193ULL; }
   gen_fnvchain(buf,1265,sd); tested++;
   if(check(buf)){ printf("HIT fnvchain key='%s'\n", keys[k]); return 0; }
 }

 fprintf(stderr,"NO HIT total tested=%lld\n", tested);
 return 1;
}
