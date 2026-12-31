# Disassemble whole functions (bounds from .pdata) of a PE, by export name or RVA.
import sys, struct, bisect, capstone, pefile, re
sys.path.insert(0, __import__('os').path.dirname(__import__('os').path.abspath(__file__)))
from rgl_exports import exports
class Lib:
    def __init__(self, path):
        self.pe, self.img, self.ex = exports(path)
        self.base = self.pe.OPTIONAL_HEADER.ImageBase
        d = self.pe.OPTIONAL_HEADER.DATA_DIRECTORY[3]
        self.funcs = sorted(struct.unpack_from("<III", self.img, d.VirtualAddress + 12 * i)[:2] for i in range(d.Size // 12))
        self.starts = [f[0] for f in self.funcs]
        self.rev = {}
        for n, a in self.ex.items(): self.rev.setdefault(a, []).append(n)
        self.md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64); self.md.detail = True
    def bounds(self, rva):
        i = bisect.bisect_right(self.starts, rva) - 1
        return self.funcs[i]
    def find(self, part):
        c = [(n, a) for n, a in self.ex.items() if part in n]
        return c
    def dis(self, start, end=None, limit=100000):
        if end is None: end = self.bounds(start)[1]
        out = []
        for ins in self.md.disasm(bytes(self.img[start:end]), self.base + start):
            rva = ins.address - self.base; note = ''
            if ins.mnemonic == 'call' or ins.mnemonic.startswith('j'):
                op = ins.operands[0]
                if op.type == capstone.x86.X86_OP_IMM:
                    t = op.imm - self.base
                    note = ' ; ' + (self.rev[t][0][:60] if t in self.rev else 'rva ' + hex(t))
            out.append('%07x  %-7s %s%s' % (rva, ins.mnemonic, ins.op_str, note))
            if len(out) >= limit: break
        return out
def norm(line):
    # drop address column and notes, hide rip displacements and direct branch targets
    body = line[9:] if re.match(r'^[0-9a-f]{7}  ', line) else line
    body = body.split(' ; ')[0].rstrip()
    body = re.sub(r'rip [+-] 0x[0-9a-f]+', 'rip+X', body)
    m = re.match(r'^(call|j\w+)\s+0x[0-9a-f]+$', body)
    if m: body = m.group(1) + ' T'
    return re.sub(r'\s+', ' ', body)
if __name__ == '__main__':
    lib = Lib(sys.argv[1])
    for want in sys.argv[2:]:
        if want.startswith('0x'): start = int(want, 16); print('#', want)
        else:
            c = lib.find(want)
            if len(c) != 1: print('matches', len(c), [n[:90] for n, a in c][:8]); continue
            start = c[0][1]; print('#', c[0][0][:140], hex(start), 'end', hex(lib.bounds(start)[1]))
        for l in lib.dis(start): print(l)
