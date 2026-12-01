import dnfile, sys
from dncil.cil.body import CilMethodBody
from dncil.cil.body.reader import CilMethodBodyReaderBase
from dncil.clr.token import Token, StringToken, InvalidToken
from dncil.cil.error import MethodBodyFormatError
pe = dnfile.dnPE(sys.argv[1]); md = pe.net.mdtables
TABLES = {1:"TypeRef",2:"TypeDef",4:"Field",6:"MethodDef",10:"MemberRef",27:"TypeSpec",43:"MethodSpec"}
def tokname(tok):
    try:
        t = tok.table; r = tok.rid
        name = TABLES.get(t)
        if not name: return str(tok)
        row = getattr(md, name).rows[r-1]
        if name=="MemberRef":
            cls = row.Class.row
            cn = getattr(cls,'TypeName',None) or getattr(cls,'Name','?')
            return f"{cn}::{row.Name}"
        if name=="MethodDef": return f"{owner.get(r,'?')}::{row.Name}"
        if name=="Field": return f"{fowner.get(r,'?')}::{row.Name}"
        if name in("TypeRef","TypeDef"): return f"{row.TypeName}"
        if name=="MethodSpec":
            m = row.Method.row; return f"{m.Name}<>"
        return name
    except Exception as e: return str(tok)
owner={}; fowner={}
for t in md.TypeDef.rows:
    for m in (t.MethodList or []): owner[m.row_index]=str(t.TypeName)
    for f in (t.FieldList or []): fowner[f.row_index]=str(t.TypeName)
class R(CilMethodBodyReaderBase):
    def __init__(s, off): s.off=off
    def read(s, n):
        d = pe.get_data(s.off, n); s.off+=n; return d
    def tell(s): return s.off
    def seek(s,o): s.off=o; return o
    def get_token(s, v): 
        t = Token(v); return t
    def read_token(s):
        return Token(int.from_bytes(s.read(4),'little'))
cls, meth = sys.argv[2].split("::")
for t in md.TypeDef.rows:
    if str(t.TypeName)!=cls: continue
    for i,m in enumerate(t.MethodList or []):
        if str(m.row.Name)!=meth: continue
        if not m.row.Rva: continue
        off = m.row.Rva
        body = CilMethodBody(R(off))
        print(f"### {cls}::{meth} #{i} size={body.code_size}")
        for ins in body.instructions:
            op = ins.operand
            s = tokname(op) if isinstance(op, Token) and not isinstance(op,StringToken) else (pe.net.user_strings.get(op.rid).value if isinstance(op,StringToken) else op)
            print(f"  {ins.offset:05x} {ins.opcode.name} {s if s is not None else ''}")
