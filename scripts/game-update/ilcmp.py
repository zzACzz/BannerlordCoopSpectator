import re,sys
def load(p):
    out={}; stack=[]; cur=None; pending=False
    for ln in open(p,encoding='utf-8',errors='replace'):
        s=ln.strip()
        if s.startswith('.class '):
            stack.append(s.split()[-1]); continue
        if s.startswith('} // end of class'):
            if stack: stack.pop()
            cur=None; pending=False; continue
        if s.startswith('.method '):
            pending=True; cur=None; continue
        if pending:
            mm=re.search(r"([\w.<>`']+)\s*\(",s)
            if mm and not s.startswith('.') and not s.startswith('['):
                cur=out.setdefault(('/'.join(stack),mm.group(1).strip("'")),[]); pending=False
            continue
        if s.startswith('} // end of method'): cur=None; continue
        if cur is not None and re.match(r'IL_[0-9a-f]{4}:',s): cur.append(s)
    return out
def norm(l): return re.sub(r'\s+',' ',re.sub(r'[CD]:\\\\BuildAgent','X:\\\\BuildAgent',l))
def find(d,cls,meth):
    return [k for k in d if k[0].split('/')[-1].split('.')[-1]==cls and k[1]==meth]
off=lambda l:int(l[3:7],16)
