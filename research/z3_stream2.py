import struct, sys, z3
ks = open('/home/user/yunlan-xianyuan/research/ks_fat.bin','rb').read()
known = [(0,26),(53,71),(87,96),(402,1265)]
def is_known(i): return any(a<=i<b for a,b in known)
cons = []
for k in range(len(ks)//4):
    for j in range(4):
        if is_known(k*4+j):
            cons.append((k, j, ks[k*4+j]))
# split: early block (u32 idx < 30) and big block
early = [x for x in cons if x[0] < 30]
big = [x for x in cons if x[0] >= 100]
print('early', len(early), 'big', len(big), file=sys.stderr)

def build_chain(a, b, c, steps):
    x, y, z, w = [z3.BitVec(f's{i}', 32) for i in range(4)]
    st = [x, y, z, w]
    chain = [st]
    for _ in range(steps):
        xx, yy, zz, ww = st
        t = xx ^ (xx << a)
        st = [yy, zz, ww, ww ^ (ww >> b) ^ (t ^ (t >> c))]
        chain.append(st)
    return chain, [x, y, z, w]

def check(chain, s, cons, emit):
    sol = z3.Solver()
    for k, j, v in cons:
        word = chain[k][emit]
        sol.add(z3.Extract(8*j+7, 8*j, word) == v)
    r = sol.check()
    if r == z3.sat:
        m = sol.model()
        return [m[si] for si in s]
    return None

hits = []
for (a, b, c) in [(11,19,8),(7,9,13),(13,17,5),(17,9,5),(11,8,19),(9,7,13),(18,9,7),(13,7,17),(11,6,16),(5,7,8)]:
    chain, s = build_chain(a, b, c, 320)
    for emit in (3, 2, 1, 0):
        # quick: early constraints first
        r1 = check(chain, s, early, emit)
        if r1 is None:
            continue
        r2 = check(chain, s, early + big, emit)
        if r2:
            vals = [hex(z3.simplify(v).as_long()) for v in r2]
            print('HIT xs128', (a,b,c), 'emit', emit, vals)
            hits.append(((a,b,c), emit, vals))
    # stream = state words in rotation: output(n) = chain[floor(n/4)][n%4]... skip this variant for now
if not hits:
    print('xs128 configs: no sat')
