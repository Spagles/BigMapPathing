import dnfile, sys
pe = dnfile.dnPE(sys.argv[1]); md = pe.net.mdtables
want = set(sys.argv[3].split(','))
for t in md.TypeDef.rows:
    if str(t.TypeName) != sys.argv[2]: continue
    for m in (t.MethodList or []):
        r = m.row
        if str(r.Name) in want:
            names = [str(p.row.Name) for p in (r.ParamList or [])]
            print(t.TypeName, r.Name, names)
