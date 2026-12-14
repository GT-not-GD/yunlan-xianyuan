import struct, sys, z3
ks = open('/home/user/yunlan-xianyuan/research/ks_fat.bin','rb').read()
known = [(0,26),(53,71),(87,96),(402,1265)]
def is_known(i): return any(a<=i<b for a,b in known)
# constraints: list of (u32_index, byte_in_u32, byte_value) for file-aligned u32s
cons = []
for k in range(len(ks)//4):
    for j in range(4):
        if is_known(k*4+j):
            cons.append((k, j, ks[k*4+j]))
print('byte constraints:', len(cons), file=sys.stderr)

def solve_xorshift128(a, b, c, emit, skip, extract='LE'):
    s = [z3.BitVec(f's{i}', 32) for i in range(4)]
    st = s[:]
    def step(st):
        x, y, z, w = st
        t = x ^ (x << a)
        return [y, z, w, w ^ (w >> b) ^ (t ^ (t >> c))]
    # advance skip
    for _ in range(skip):
        st = step(st)
    maxn = max(k for k,_,_ in cons)
    results = {}
    ok = True
    solver = z3.Solver()
    for k, j, v in cons:
        # need output at u32 index k: compute state after k steps from initial (emit from state after emit-step semantics)
        # lazily compute state chain up to k
        pass
    # compute chain incrementally
    chain = [st]
    for n in range(maxn):
        chain.append(step(chain[-1]))
    for k, j, v in cons:
        word = chain[k][emit]  # emit state word after k steps
        if extract == 'BE':
            byte = z3.Extract(31-8*j, 24-8*j, word)
        else:
            byte = z3.Extract(8*j+7, 8*j, word)
        solver.add(byte == v)
    r = solver.check()
    if r == z3.sat:
        m = solver.model()
        return [m[s[i]] for i in range(4)]
    return None

def solve_xoshiro128(skip, emit_mode='result'):
    s = [z3.BitVec(f'x{i}', 32) for i in range(4)]
    st = s[:]
    def rotl(x, n):
        return z3.RotateLeft(x, n)
    def step(st):
        result = rotl(st[1] * 5, 7) * 9
        t = st[1] << 9
        st2 = [st[2] ^ st[0], st[3] ^ st[1], st[1] ^ t, st[0] ^ (st[2] ^ t) ^ ((st[3] ^ st[1]) << 17) if False else (st[3] ^ st[1])]
        # standard xoshiro128: s1<<9 ... proper:
        # result = rotl(s1*5,7)*9; t=s1<<9; s2^=s0; s3^=s1; s1^=s2; s0^=s3; s2^=t; s3=rotl(s3,11)
        s0, s1, s2, s3 = st
        ns2 = s2 ^ s0
        ns3 = s3 ^ s1
        ns1 = s1 ^ ns2
        ns0 = s0 ^ ns3
        ns2 = ns2 ^ (s1 << 9) if False else (ns2 ^ t)
        ns3 = z3.RotateLeft(ns3, 11)
        return [ns0, ns1, ns2, ns3], result
    # simpler: model returns result each step
    st = s[:]
    maxn = max(k for k,_,_ in cons)
    solver = z3.Solver()
    results = {}
    for n in range(maxn+1):
        st, result = step(st)
        results[n] = result
    for k, j, v in cons:
        byte = z3.Extract(8*j+7, 8*j, results[k])
        solver.add(byte == v)
    if solver.check() == z3.sat:
        m = solver.model()
        return [m[s[i]] for i in range(4)]
    return None

def solve_pcg32(skip):
    state = z3.BitVec('st', 64)
    inc = z3.BitVec('inc', 64)
    old = state
    # pcg32 step: state = old*6364136223846793005 + inc; xorshifted = ((old>>18)^old)>>27; rot = old>>59
    def outs(oldstate):
        xs = z3.Extract(63, 0, ((oldstate >> z3.BitVecVal(18, 64)) ^ oldstate) >> z3.BitVecVal(27, 64))
        xs32 = z3.Extract(31, 0, xs)
        rot = z3.Extract(6, 0, oldstate >> z3.BitVecVal(59, 64))
        # rotate right32 by rot
        r = xs32
        # do symbolic rotate: ite chain
        res = xs32
        for sh in range(1, 32):
            res = z3.If(rot == sh, z3.RotateRight(xs32, sh), res)
        return res
    solver = z3.Solver()
    solver.add(inc & 1 == 1)
    st = state
    maxn = max(k for k,_,_ in cons)
    for n in range(maxn+1):
        o = outs(st)
        for k, j, v in cons:
            if k == n:
                byte = z3.Extract(8*j+7, 8*j, o)
                solver.add(byte == v)
        st = st * z3.BitVecVal(6364136223846793005, 64) + inc
    r = solver.check()
    if r == z3.sat:
        m = solver.model()
        return m[state], m[inc]
    return None

found = False
# xorshift128 configs
for (a, b, c) in [(11,19,8),(7,9,13),(13,17,5),(17,9,5),(11,8,19),(9,7,13),(18,9,7),(13,7,17)]:
    for emit in (3, 2, 1, 0):
        for skip in (0, 1, 2):
            for ext in ('LE',):
                r = solve_xorshift128(a, b, c, emit, skip, ext)
                if r:
                    print('XORSHIFT128 HIT', (a,b,c), 'emit', emit, 'skip', skip, [hex(z3.simplify(x).as_long()) for x in r])
                    found = True
if not found:
    print('xorshift128 family: no sat')
# xoshiro
r = solve_xoshiro128(0)
print('xoshiro128:', r and [hex(z3.simplify(x).as_long()) for x in r])
# pcg32 (may be slow)
print('solving pcg32...', file=sys.stderr)
r = solve_pcg32(0)
print('pcg32:', r and (hex(z3.simplify(r[0]).as_long()), hex(z3.simplify(r[1]).as_long())))
