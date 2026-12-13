import sys
ks = open('/home/user/yunlan-xianyuan/research/ks_fat.bin','rb').read()
known = [(0,26),(53,71),(87,96),(402,1265)]
def is_known(i): return any(a<=i<b for a,b in known)
cons = [(p, ks[p]) for p in range(len(ks)) if is_known(p)]
print('constraints:', len(cons), file=sys.stderr)

# linear forms: each value word = list of 32 ints (128-bit masks over state bits s0..s3)
def word_zero(): return [0]*32
def word_from_state(w):  # identity: bit i of word w = state bit w*32+i
    return [1 << (w*32 + i) for i in range(32)]
def wxor(a, b): return [x ^ y for x, y in zip(a, b)]
def wshl(a, n):
    if n >= 32: return word_zero()
    return [0]*n + a[:32-n]
def wshr(a, n):
    if n >= 32: return word_zero()
    return a[n:] + [0]*n

def xs_chain(a, b, c, n):
    st = [word_from_state(i) for i in range(4)]
    chain = [st]
    for _ in range(n):
        x, y, z, w = st
        t = wxor(x, wshl(x, a))
        st = [y, z, w, wxor(wxor(w, wshr(w, b)), wxor(t, wshr(t, c)))]
        chain.append(st)
    return chain

def gf2_solve(rows):
    # rows: list of (mask128:int, rhs_bit:int)
    pivots = {}
    for mask, rhs in rows:
        while mask:
            p = mask.bit_length() - 1
            if p in pivots:
                m2, r2 = pivots[p]
                mask ^= m2; rhs ^= r2
            else:
                pivots[p] = (mask, rhs)
                break
        else:
            if rhs: return None  # 0 = 1 inconsistent
    return True  # consistent (solution exists)

def try_model(chain, mapping, emit, sh, skip, cons):
    rows = []
    for p, v in cons:
        idx = p - skip
        if idx < 0: return False
        if mapping == 'Ma':
            w = chain[idx // 4][emit]; bits = [(idx % 4)*8 + j for j in range(8)]
        elif mapping == 'Mb':
            w = chain[idx][emit]; bits = [sh*8 + j for j in range(8)]
        elif mapping == 'Mrot':
            w = chain[idx // 4][idx % 4]; bits = [(idx % 4)*8 + j for j in range(8)]
        else:
            return False
        for j in range(8):
            rows.append((w[bits[j]], (v >> j) & 1))
    return gf2_solve(rows)

hits = []
configs128 = []
for a in (7, 9, 11, 13, 17, 18):
    for b in (5, 7, 8, 9, 13, 17, 19):
        for c in (5, 7, 8, 9, 13, 17, 19):
            if len(set((a, b, c))) < 3: continue
            configs128.append((a, b, c))
print('configs:', len(configs128), file=sys.stderr)
for (a, b, c) in configs128:
    chain = xs_chain(a, b, c, 1300)
    for mapping in ('Ma', 'Mb', 'Mrot'):
        emits = (3, 2, 1, 0) if mapping in ('Ma', 'Mb') else (None,)
        shs = (0, 1, 2, 3) if mapping == 'Mb' else (None,)
        for emit in emits:
            for sh in shs:
                for skip in (0, 1, 2, 3, 4):
                    if try_model(chain, mapping, emit, sh, skip, cons):
                        hits.append((a, b, c, mapping, emit, sh, skip))
                        print('HIT', hits[-1])
if not hits:
    print('ALL LINEAR MODELS: no sat')
