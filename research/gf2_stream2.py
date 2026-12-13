import sys
ks = open('/home/user/yunlan-xianyuan/research/ks_fat.bin','rb').read()
known = [(0,26),(53,71),(87,96),(402,1265)]
def is_known(i): return any(a<=i<b for a,b in known)
cons = [(p, ks[p]) for p in range(len(ks)) if is_known(p)]

# ---- generic linear machinery over N-bit state, word width W ----
def make_lin(state_bits, wbits):
    def wzero(): return [0]*wbits
    def wid(b):  # word b (b-th word of state)
        return [1 << (b*wbits + i) if b*wbits + i < state_bits else 0 for i in range(wbits)]
    return wzero, wid
def wxor(a, b): return [x ^ y for x, y in zip(a, b)]
def wshl(a, n):
    if n >= len(a): return [0]*len(a)
    return [0]*n + a[:len(a)-n]
def wshr(a, n):
    if n >= len(a): return [0]*len(a)
    return a[n:] + [0]*n

def gf2_solve(rows):
    pivots = {}
    for mask, rhs in rows:
        while mask:
            p = mask.bit_length() - 1
            if p in pivots:
                m2, r2 = pivots[p]; mask ^= m2; rhs ^= r2
            else:
                pivots[p] = (mask, rhs); break
        else:
            if rhs: return False
    return True

# ---- xorshift64: state = 64 bits (1 word) ----
def xs64_chain(a, b, c, n):
    wzero, wid = make_lin(64, 64)
    st = [wid(0)]
    chain = [st[0]]
    for _ in range(n):
        s = chain[-1]
        t = wxor(s, wshl(s, a)) if False else [x ^ y for x, y in zip(s, wshl(s, a))]
        s2 = [x ^ y for x, y in zip([x ^ y for x, y in zip(s, wshr(s, b))], [x ^ y for x, y in zip(t, wshr(t, c))])]
        chain.append(s2)
    return chain

hits = []
# xs64 mapping: u64 LE: position p -> word chain[p//8], byte p%8 ; BE similar; Mb: chain[p] byte sh
for a in (7, 9, 11, 13, 17, 19, 21, 25):
    for b in (5, 7, 8, 9, 13, 17):
        for c in (5, 7, 8, 9, 13, 17):
            if len(set((a,b,c))) < 3: continue
            chain = xs64_chain(a, b, c, 1300)
            for skip in (0, 1, 2, 3, 4):
                # u64 LE
                rows = []
                ok = True
                for p, v in cons:
                    idx = p - skip
                    if idx < 0: ok = False; break
                    w = chain[idx // 8]
                    for j in range(8):
                        rows.append((w[(idx % 8)*8 + j], (v >> j) & 1))
                if ok and gf2_solve(rows):
                    print('HIT xs64 LE', (a,b,c), skip); hits.append(1)
                # u64 BE
                rows = []
                for p, v in cons:
                    idx = p - skip
                    w = chain[idx // 8]
                    bi = 7 - (idx % 8)
                    for j in range(8):
                        rows.append((w[bi*8 + j], (v >> j) & 1))
                if gf2_solve(rows):
                    print('HIT xs64 BE', (a,b,c), skip); hits.append(1)
                # Mb byte-per-output
                for sh in range(8):
                    rows = []
                    for p, v in cons:
                        idx = p - skip
                        w = chain[idx]
                        for j in range(8):
                            rows.append((w[sh*8 + j], (v >> j) & 1))
                    if gf2_solve(rows):
                        print('HIT xs64 Mb', (a,b,c), skip, sh); hits.append(1)

# ---- xorshift128+ : state 2x u64, output = s0 + s1 (LINEAR? addition is NOT gf2-linear) -> skip ----
# but output = s0 ^ s1 IS linear (xorshift128+ variant sometimes) -> test
def xs128p_chain(a, b, c, n):
    wzero, wid = make_lin(128, 64)
    s0, s1 = wid(0), wid(1)
    chain = [(s0, s1)]
    for _ in range(n):
        x, y = chain[-1]
        # xoshiro-ish xorshift128 step (Marsaglia xs128 for u64): 
        # x^=x<<23; x^=x>>17; x^=y; (y>>26 style) — use: s1 ^= s1>>... variants below
        nx = [u ^ v for u, v in zip([u ^ v for u, v in zip(x, wshl(x, 23))], [u ^ v for u, v in zip([u ^ v for u, v in zip([u ^ v for u, v in zip(x, wshl(x, 23))], wshr([u ^ v for u, v in zip(x, wshl(x, 23))], 17))], y)])]
        ny = [u ^ v for u, v in zip(y, wshr(y, 26))]
        chain.append((nx, ny))
    return chain
# skip: addition not linear; test xor-combination output only
for cfg in [(23, 17, 26), (11, 8, 19)]:
    pass  # structure varies too much; do z3 below instead

if not hits: print('xs64: no sat')
