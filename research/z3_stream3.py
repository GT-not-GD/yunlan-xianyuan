import sys, z3
ks = open('/home/user/yunlan-xianyuan/research/ks_fat.bin','rb').read()
known = [(0,26),(53,71),(87,96),(402,1265)]
def is_known(i): return any(a<=i<b for a,b in known)
# cons as (pos, byteval)
cons = [(p, ks[p]) for p in range(len(ks)) if is_known(p)]
early = [c for c in cons if c[0] < 100]
big = [c for c in cons if c[0] >= 400]
print('early', len(early), 'big', len(big), file=sys.stderr)

def xs_chain(a, b, c, n):
    st = [z3.BitVec(f's{i}', 32) for i in range(4)]
    chain = [st]
    for _ in range(n):
        x, y, z, w = st
        t = x ^ (x << a)
        st = [y, z, w, w ^ (w >> b) ^ (t ^ (t >> c))]
        chain.append(st)
    return chain

def solve_model(chain, svars, cons, mapping, emit=None, sh=None, skip=0):
    sol = z3.Solver()
    for p, v in cons:
        idx = p - skip
        if idx < 0: return None
        if mapping == 'Ma':   # u32 LE stream: word idx//4, byte p%4 -> emit word
            w = chain[idx // 4][emit]
            byte = z3.Extract(8*(idx % 4)+7, 8*(idx % 4), w)
        elif mapping == 'MaBE':
            w = chain[idx // 4][emit]
            byte = z3.Extract(31-8*(idx % 4), 24-8*(idx % 4), w)
        elif mapping == 'Mb':   # byte-per-output, fixed shift
            w = chain[idx][emit]
            byte = z3.Extract(8*sh+7, 8*sh, w)
        elif mapping == 'Mrot':  # state dump: word = chain[p//4][p%4]
            w = chain[idx // 4][idx % 4]
            byte = z3.Extract(8*(idx % 4)+7, 8*(idx % 4), w)
        sol.add(byte == v)
    r = sol.check()
    if r == z3.sat:
        m = sol.model()
        return [m[s] for s in svars]
    return None

hits = []
# --- xs128 ---
for (a, b, c) in [(11,19,8),(7,9,13),(13,17,5),(17,9,5),(11,8,19),(9,7,13)]:
    chain = xs_chain(a, b, c, 1300)
    svars = chain[0]
    for mapping in ('Ma', 'MaBE', 'Mb', 'Mrot'):
        for emit in ((3,2,1,0) if mapping in ('Ma','MaBE','Mb') else (None,)):
            for sh in ((0,1,2,3) if mapping == 'Mb' else (None,)):
                r = solve_model(chain, svars, early, mapping, emit, sh, 0)
                if r is None: continue
                r2 = solve_model(chain, svars, early + big, mapping, emit, sh, 0)
                if r2:
                    vals = [hex(z3.simplify(v).as_long()) for v in r2]
                    print('HIT xs128', (a,b,c), mapping, emit, sh, vals)
                    hits.append(1)
if not hits: print('xs128 all: no sat')
