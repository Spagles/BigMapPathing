import dnfile, sys, re
pe = dnfile.dnPE(sys.argv[1])
md = pe.net.mdtables
pat = re.compile(sys.argv[2], re.I)
tds = md.TypeDef.rows
for i, t in enumerate(tds):
    full = f"{t.TypeNamespace}.{t.TypeName}"
    if pat.search(full):
        start = t.MethodList[0].row_index if t.MethodList else None
        meths = [m.row.Name for m in t.MethodList] if t.MethodList else []
        print(full, f"({len(meths)} methods)")
        if len(sys.argv) > 3:
            for m in meths: print("   ", m)
