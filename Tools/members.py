import dnfile, sys
pe = dnfile.dnPE(sys.argv[1]); md = pe.net.mdtables
want = set(sys.argv[2].split(','))
for t in md.TypeDef.rows:
    if f"{t.TypeNamespace}.{t.TypeName}" in want or str(t.TypeName) in want:
        print(f"== {t.TypeNamespace}.{t.TypeName}")
        print("  fields:", ", ".join(str(f.row.Name) for f in (t.FieldList or [])))
        print("  methods:", ", ".join(str(m.row.Name) for m in (t.MethodList or [])))
