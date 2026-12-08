namespace QCEditor.Nrbf;

/// <summary>Convenience helpers on top of the raw NRBF tree: collections, enums, primitive conversion, mutations.</summary>
public static class NrbfExt
{
    // ---------------- traversal ----------------

    /// <summary>All records in exact stream (write) order.</summary>
    public static IEnumerable<Node> Walk(this NrbfDocument d)
    {
        foreach (var t in d.TopLevel)
            foreach (var n in WalkNode(t)) yield return n;
    }

    private static IEnumerable<Node> WalkNode(Node n)
    {
        yield return n;
        IEnumerable<object> kids = n switch
        {
            ClassNode c => c.Values.Where(v => v is Node)!,
            ObjArrayNode o => o.Items,
            BinaryArrayNode b => b.Items.Where(v => v is Node)!,
            _ => Array.Empty<object>()
        };
        foreach (var k in kids)
            foreach (var x in WalkNode((Node)k)) yield return x;
    }

    // ---------------- resolving ----------------

    public static ClassNode Obj(this NrbfDocument d, ClassNode c, string member)
        => c == null ? null : d.Resolve(c[member]) as ClassNode;

    public static string Str(this NrbfDocument d, object v) => d.Resolve(v) switch
    {
        StringNode s => s.Value,
        _ => v as string
    };

    public static int EnumValue(this NrbfDocument d, object v)
        => d.Resolve(v) is ClassNode c && c.Values.Length > 0 ? Convert.ToInt32(c.Values[0]) : 0;

    public static void SetEnum(this NrbfDocument d, object v, int value)
    {
        if (d.Resolve(v) is ClassNode c && c.Values.Length > 0) c.Values[0] = ConvertPrim((PrimType)c.Meta.Extra![0]!, value);
    }

    // ---------------- primitives ----------------

    public static double Num(this ClassNode c, string m)
    {
        if (c == null) return 0;
        var v = c[m];
        return v switch { null => 0, bool b => b ? 1 : 0, IConvertible ic when v is not string => ic.ToDouble(null), _ => 0 };
    }

    public static bool Bool(this ClassNode c, string m) => c != null && c[m] is bool b && b;

    public static void Set(this ClassNode c, string m, object value)
    {
        if (c == null) return;
        var t = c.PrimOf(m);
        if (t == null) throw new InvalidOperationException(m + QCEditor.Core.Loc.T(" ist kein primitives Feld", " is not a primitive field"));
        c[m] = ConvertPrim(t.Value, value);
    }

    public static object ConvertPrim(PrimType t, object v)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        return t switch
        {
            PrimType.Boolean => Convert.ToBoolean(v, ci),
            PrimType.Byte => (byte)Math.Clamp(Convert.ToDouble(v, ci), byte.MinValue, byte.MaxValue),
            PrimType.SByte => (sbyte)Math.Clamp(Convert.ToDouble(v, ci), sbyte.MinValue, sbyte.MaxValue),
            PrimType.Int16 => (short)Math.Clamp(Convert.ToDouble(v, ci), short.MinValue, short.MaxValue),
            PrimType.UInt16 => (ushort)Math.Clamp(Convert.ToDouble(v, ci), ushort.MinValue, ushort.MaxValue),
            PrimType.Int32 => (int)Math.Clamp(Math.Round(Convert.ToDouble(v, ci)), int.MinValue, int.MaxValue),
            PrimType.UInt32 => (uint)Math.Clamp(Math.Round(Convert.ToDouble(v, ci)), 0, uint.MaxValue),
            PrimType.Int64 or PrimType.TimeSpan or PrimType.DateTime => v is long l ? l : (long)Math.Clamp(Math.Round(Convert.ToDouble(v, ci)), long.MinValue, long.MaxValue),
            PrimType.UInt64 => v is ulong ul ? ul : (ulong)Math.Max(0, Math.Round(Convert.ToDouble(v, ci))),
            PrimType.Single => Convert.ToSingle(v, ci),
            PrimType.Double => Convert.ToDouble(v, ci),
            PrimType.Char => Convert.ToChar(v, ci),
            PrimType.String or PrimType.Decimal => Convert.ToString(v, ci) ?? "",
            _ => v
        };
    }

    // ---------------- collections ----------------

    private static IEnumerable<Node> ArrayNodes(NrbfDocument d, object arr)
    {
        switch (d.Resolve(arr))
        {
            case BinaryArrayNode b:
                foreach (var it in b.Items) if (it is Node n && n is not NullMultipleNode && n is not NullNode) yield return d.Resolve(n);
                break;
            case ObjArrayNode o:
                foreach (var n in o.Items) if (n is not NullMultipleNode && n is not NullNode) yield return d.Resolve(n);
                break;
        }
    }

    /// <summary>Dictionary&lt;K,V&gt; → KeyValuePair class nodes (members "key" / "value").</summary>
    public static List<ClassNode> DictPairs(this NrbfDocument d, ClassNode dict)
        => dict == null || !dict.Has("KeyValuePairs") ? new() : ArrayNodes(d, dict["KeyValuePairs"]).OfType<ClassNode>().ToList();

    public static List<Node> SetItems(this NrbfDocument d, ClassNode set)
        => set == null || !set.Has("Elements") ? new() : ArrayNodes(d, set["Elements"]).ToList();

    public static List<string> SetStrings(this NrbfDocument d, ClassNode set)
        => d.SetItems(set).OfType<StringNode>().Select(s => s.Value).ToList();

    public static List<Node> ListItems(this NrbfDocument d, ClassNode list)
    {
        if (list == null || !list.Has("_items")) return new();
        int size = (int)list.Num("_size");
        return ArrayNodes(d, list["_items"]).Take(size).ToList();
    }

    public static ClassNode DictFind(this NrbfDocument d, ClassNode dict, string key)
        => d.DictPairs(dict).FirstOrDefault(p => d.Str(p["key"]) == key);

    // ---------------- mutations ----------------

    public static int NewNegativeId(this NrbfDocument d) => Math.Min(-1, d.Objects.Keys.DefaultIfEmpty(0).Min() - 1);
    public static int NewPositiveId(this NrbfDocument d) => Math.Max(1, d.Objects.Keys.DefaultIfEmpty(0).Max() + 1);

    /// <summary>Add a boxed enum value to a HashSet&lt;TEnum&gt; whose Elements array already holds at least one item.</summary>
    public static bool AddEnumToSet(this NrbfDocument d, ClassNode set, int value)
    {
        if (d.Resolve(set["Elements"]) is not BinaryArrayNode arr) return false;
        var existing = arr.Items.OfType<ClassNode>().ToList();
        if (existing.Any(e => Convert.ToInt32(e.Values[0]) == value)) return true;
        var template = existing.FirstOrDefault();
        if (template == null) return false;
        var node = new ClassNode
        {
            RecordType = 1,
            Id = d.NewNegativeId(),
            MetadataId = template.RecordType == 1 ? template.MetadataId : template.Id,
            Meta = template.Meta,
            Values = new object[] { ConvertPrim((PrimType)template.Meta.Extra![0]!, value) }
        };
        d.Objects[node.Id] = node;
        arr.Items.Add(node);
        arr.Lengths[0] = arr.Items.Count;
        BumpSet(set, arr.Items.Count);
        return true;
    }

    public static bool RemoveEnumFromSet(this NrbfDocument d, ClassNode set, int value)
    {
        if (d.Resolve(set["Elements"]) is not BinaryArrayNode arr) return false;
        var node = arr.Items.OfType<ClassNode>().FirstOrDefault(e => Convert.ToInt32(e.Values[0]) == value);
        if (node == null) return true;
        int idx = arr.Items.IndexOf(node);
        arr.Items.RemoveAt(idx);
        arr.Lengths[0] = arr.Items.Count;
        d.Objects.Remove(node.Id);
        if (node.RecordType != 1) PromoteMetadata(d, node);
        BumpSet(set, -1);
        return true;
    }

    /// <summary>True when the HashSet&lt;string&gt; has an Elements array we can safely grow or shrink.</summary>
    public static bool CanEditStringSet(this NrbfDocument d, ClassNode set)
        => set != null && set.Has("Elements") && d.Resolve(set["Elements"]) is ObjArrayNode;

    /// <summary>Add a string to a HashSet&lt;string&gt;. Needs an existing Elements array (non-empty set as written by .NET).</summary>
    public static bool AddStringToSet(this NrbfDocument d, ClassNode set, string value)
    {
        if (!d.CanEditStringSet(set)) return false;
        var arr = (ObjArrayNode)d.Resolve(set["Elements"])!;
        if (arr.Items.Any(n => d.Resolve(n) is StringNode s && s.Value == value)) return true;
        if (arr.Items.Any(n => n is NullMultipleNode || n is NullNode)) return false; // unexpected layout – leave untouched
        var node = new StringNode { Id = d.NewPositiveId(), Value = value };
        d.Objects[node.Id] = node;
        arr.Items.Add(node);
        arr.Length = arr.Items.Count;
        if (set.Has("Count")) set.Set("Count", arr.Length);
        BumpSet(set, arr.Length);
        return true;
    }

    /// <summary>Remove a string from a HashSet&lt;string&gt;. A string record that other places reference is moved to the first referencing place.</summary>
    public static bool RemoveStringFromSet(this NrbfDocument d, ClassNode set, string value)
    {
        if (!d.CanEditStringSet(set)) return false;
        var arr = (ObjArrayNode)d.Resolve(set["Elements"])!;
        int idx = arr.Items.FindIndex(n => d.Resolve(n) is StringNode s && s.Value == value);
        if (idx < 0) return true;
        var item = arr.Items[idx];
        arr.Items.RemoveAt(idx);
        if (item is StringNode sn)
        {
            // someone else may point at this record: hand the definition over to the first reference
            bool moved = false;
            foreach (var n in d.Walk().ToList())
            {
                if (moved) break;
                switch (n)
                {
                    case ClassNode c:
                        for (int i = 0; i < c.Values.Length && !moved; i++)
                            if (c.Values[i] is RefNode r && r.IdRef == sn.Id) { c.Values[i] = sn; moved = true; }
                        break;
                    case ObjArrayNode oa:
                        for (int i = 0; i < oa.Items.Count && !moved; i++)
                            if (oa.Items[i] is RefNode r && r.IdRef == sn.Id) { oa.Items[i] = sn; moved = true; }
                        break;
                    case BinaryArrayNode ba:
                        for (int i = 0; i < ba.Items.Count && !moved; i++)
                            if (ba.Items[i] is RefNode r && r.IdRef == sn.Id) { ba.Items[i] = sn; moved = true; }
                        break;
                }
            }
            if (!moved) d.Objects.Remove(sn.Id);
        }
        arr.Length = arr.Items.Count;
        if (set.Has("Count")) set.Set("Count", arr.Length);
        BumpSet(set, -1);
        return true;
    }

    /// <summary>The removed node carried the class metadata. The first later record that referenced it becomes the new carrier.</summary>
    private static void PromoteMetadata(NrbfDocument d, ClassNode removed)
    {
        var users = d.Walk().OfType<ClassNode>().Where(c => c.RecordType == 1 && c.MetadataId == removed.Id).ToList();
        if (users.Count == 0) return;
        var heir = users[0];
        heir.RecordType = removed.RecordType;
        heir.Meta.ObjectId = heir.Id;
        if (removed.Libraries != null) heir.Libraries = removed.Libraries.Concat(heir.Libraries ?? new()).ToList();
        foreach (var u in users.Skip(1)) u.MetadataId = heir.Id;
    }

    private static void BumpSet(ClassNode set, int count)
    {
        if (set.Has("Version")) set.Set("Version", set.Num("Version") + 1);
        if (count > 0 && set.Has("Capacity") && set.Num("Capacity") < count) set.Set("Capacity", count);
    }
}
