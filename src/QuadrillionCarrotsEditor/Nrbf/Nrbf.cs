using System.Text;

namespace QCEditor.Nrbf;

// Minimal, loss-free reader/writer for the .NET Remoting Binary Format (MS-NRBF),
// the on-disk format produced by BinaryFormatter. Every record is kept as parsed
// so the file is written back byte-identical unless a value was changed.

public enum PrimType : byte
{
    Boolean = 1, Byte = 2, Char = 3, Decimal = 5, Double = 6, Int16 = 7, Int32 = 8, Int64 = 9,
    SByte = 10, Single = 11, TimeSpan = 12, DateTime = 13, UInt16 = 14, UInt32 = 15, UInt64 = 16,
    Null = 17, String = 18
}

public enum BinType : byte { Primitive = 0, String = 1, Object = 2, SystemClass = 3, Class = 4, ObjectArray = 5, StringArray = 6, PrimitiveArray = 7 }

public abstract class Node
{
    public List<LibraryNode>? Libraries; // BinaryLibrary records emitted right before this one
}

public interface IHasId { int Id { get; } }

public sealed class LibraryNode : Node { public int Id; public string Name = ""; }

public sealed class ClassMeta
{
    public int ObjectId;
    public string Name = "";
    public string[] Members = Array.Empty<string>();
    public BinType[]? Types;               // null for untyped records (2/3)
    public object?[]? Extra;                 // PrimType / string / (string,int)
    public int LibraryId;
    public int IndexOf(string m) => Array.IndexOf(Members, m);
}

public sealed class ClassNode : Node, IHasId
{
    public byte RecordType;   // 1,2,3,4,5
    public int Id { get; set; }
    public int MetadataId;    // only for RecordType 1
    public ClassMeta Meta = null!;
    public object?[] Values = Array.Empty<object?>(); // boxed primitive or Node

    public string TypeName => Meta.Name;
    public bool Has(string m) => Meta.IndexOf(m) >= 0;
    public object? this[string m]
    {
        get { int i = Meta.IndexOf(m); return i < 0 ? null : Values[i]; }
        set { int i = Meta.IndexOf(m); if (i < 0) throw new KeyNotFoundException(m); Values[i] = value; }
    }
    public PrimType? PrimOf(string m)
    {
        int i = Meta.IndexOf(m);
        if (i < 0 || Meta.Types == null || Meta.Types[i] != BinType.Primitive) return null;
        return (PrimType)Meta.Extra![i]!;
    }
    public override string ToString() => $"{Meta.Name}#{Id}";
}

public sealed class StringNode : Node, IHasId { public int Id { get; set; } public string Value = ""; }
public sealed class RefNode : Node { public int IdRef; }
public sealed class NullNode : Node { }
public sealed class NullMultipleNode : Node { public int Count; public bool Is256; }
public sealed class PrimTypedNode : Node { public PrimType Type; public object? Value; }
public sealed class EndNode : Node { }

public sealed class PrimArrayNode : Node, IHasId
{
    public int Id { get; set; }
    public PrimType Type;
    public object?[] Items = Array.Empty<object?>();
}

public sealed class ObjArrayNode : Node, IHasId
{
    public byte RecordType; // 16 object[], 17 string[]
    public int Id { get; set; }
    public int Length;
    public List<Node> Items = new(); // may contain NullMultiple entries
}

public sealed class BinaryArrayNode : Node, IHasId
{
    public int Id { get; set; }
    public byte ArrayType;
    public int[] Lengths = Array.Empty<int>();
    public int[]? LowerBounds;
    public BinType ItemType;
    public object? Extra;
    public List<object?> Items = new(); // primitives boxed, or Nodes (incl. NullMultiple)
}

public sealed class NrbfDocument
{
    public int RootId, HeaderId, Major, Minor;
    public List<Node> TopLevel = new();
    public Dictionary<int, Node> Objects = new();

    public Node? Resolve(object? v)
    {
        if (v is RefNode r) return Objects.TryGetValue(r.IdRef, out var n) ? n : null;
        return v as Node;
    }
    public Node Root => Objects[RootId];
}

public static class NrbfReader
{
    public static NrbfDocument Read(byte[] data)
    {
        using var ms = new MemoryStream(data);
        using var br = new BinaryReader(ms, Encoding.UTF8);
        var st = new State(br);
        byte rt = br.ReadByte();
        if (rt != 0) throw new InvalidDataException(QCEditor.Core.Loc.T("Kein BinaryFormatter-Header", "No BinaryFormatter header"));
        var doc = st.Doc;
        doc.RootId = br.ReadInt32(); doc.HeaderId = br.ReadInt32(); doc.Major = br.ReadInt32(); doc.Minor = br.ReadInt32();
        while (true)
        {
            var n = st.ReadRecord();
            doc.TopLevel.Add(n);
            if (n is EndNode) break;
        }
        return doc;
    }

    private sealed class State
    {
        private readonly BinaryReader _br;
        public readonly NrbfDocument Doc = new();
        private readonly Dictionary<int, ClassMeta> _metas = new();
        public State(BinaryReader br) { _br = br; }

        public Node ReadRecord()
        {
            List<LibraryNode>? libs = null;
            while (true)
            {
                byte rt = _br.ReadByte();
                if (rt == 12)
                {
                    var lib = new LibraryNode { Id = _br.ReadInt32(), Name = _br.ReadString() };
                    (libs ??= new()).Add(lib);
                    continue;
                }
                var n = ReadBody(rt);
                n.Libraries = libs;
                if (n is IHasId h) Doc.Objects[h.Id] = n;
                return n;
            }
        }

        private ClassMeta ReadClassInfo()
        {
            var m = new ClassMeta { ObjectId = _br.ReadInt32(), Name = _br.ReadString() };
            int c = _br.ReadInt32();
            m.Members = new string[c];
            for (int i = 0; i < c; i++) m.Members[i] = _br.ReadString();
            return m;
        }

        private void ReadMemberTypeInfo(ClassMeta m)
        {
            int c = m.Members.Length;
            m.Types = new BinType[c];
            m.Extra = new object?[c];
            for (int i = 0; i < c; i++) m.Types[i] = (BinType)_br.ReadByte();
            for (int i = 0; i < c; i++) m.Extra[i] = ReadExtra(m.Types[i]);
        }

        private object? ReadExtra(BinType t) => t switch
        {
            BinType.Primitive or BinType.PrimitiveArray => (PrimType)_br.ReadByte(),
            BinType.SystemClass => _br.ReadString(),
            BinType.Class => (_br.ReadString(), _br.ReadInt32()),
            _ => null
        };

        private Node ReadBody(byte rt)
        {
            switch (rt)
            {
                case 1:
                {
                    var n = new ClassNode { RecordType = 1, Id = _br.ReadInt32(), MetadataId = _br.ReadInt32() };
                    n.Meta = _metas[n.MetadataId];
                    Doc.Objects[n.Id] = n;
                    n.Values = ReadValues(n.Meta);
                    return n;
                }
                case 2: case 3: case 4: case 5:
                {
                    var m = ReadClassInfo();
                    if (rt == 4 || rt == 5) ReadMemberTypeInfo(m);
                    if (rt == 3 || rt == 5) m.LibraryId = _br.ReadInt32();
                    _metas[m.ObjectId] = m;
                    var n = new ClassNode { RecordType = rt, Id = m.ObjectId, Meta = m };
                    Doc.Objects[n.Id] = n;
                    n.Values = ReadValues(m);
                    return n;
                }
                case 6: return new StringNode { Id = _br.ReadInt32(), Value = _br.ReadString() };
                case 7:
                {
                    var a = new BinaryArrayNode { Id = _br.ReadInt32(), ArrayType = _br.ReadByte() };
                    int rank = _br.ReadInt32();
                    a.Lengths = new int[rank];
                    for (int i = 0; i < rank; i++) a.Lengths[i] = _br.ReadInt32();
                    if (a.ArrayType is 3 or 4 or 5)
                    {
                        a.LowerBounds = new int[rank];
                        for (int i = 0; i < rank; i++) a.LowerBounds[i] = _br.ReadInt32();
                    }
                    a.ItemType = (BinType)_br.ReadByte();
                    a.Extra = ReadExtra(a.ItemType);
                    Doc.Objects[a.Id] = a;
                    long total = 1; foreach (var l in a.Lengths) total *= l;
                    long got = 0;
                    while (got < total)
                    {
                        if (a.ItemType == BinType.Primitive) { a.Items.Add(ReadPrim((PrimType)a.Extra!)); got++; }
                        else
                        {
                            var n = ReadRecord();
                            a.Items.Add(n);
                            got += n is NullMultipleNode nm ? nm.Count : 1;
                        }
                    }
                    return a;
                }
                case 8: { var t = (PrimType)_br.ReadByte(); return new PrimTypedNode { Type = t, Value = ReadPrim(t) }; }
                case 9: return new RefNode { IdRef = _br.ReadInt32() };
                case 10: return new NullNode();
                case 11: return new EndNode();
                case 13: return new NullMultipleNode { Count = _br.ReadByte(), Is256 = true };
                case 14: return new NullMultipleNode { Count = _br.ReadInt32() };
                case 15:
                {
                    var a = new PrimArrayNode { Id = _br.ReadInt32() };
                    int len = _br.ReadInt32();
                    a.Type = (PrimType)_br.ReadByte();
                    a.Items = new object?[len];
                    for (int i = 0; i < len; i++) a.Items[i] = ReadPrim(a.Type);
                    return a;
                }
                case 16: case 17:
                {
                    var a = new ObjArrayNode { RecordType = rt, Id = _br.ReadInt32(), Length = _br.ReadInt32() };
                    Doc.Objects[a.Id] = a;
                    int got = 0;
                    while (got < a.Length)
                    {
                        var n = ReadRecord();
                        a.Items.Add(n);
                        got += n is NullMultipleNode nm ? nm.Count : 1;
                    }
                    return a;
                }
                default: throw new InvalidDataException(QCEditor.Core.Loc.T("Unbekannter Record-Typ ", "Unknown record type ") + $"{rt} @ {_br.BaseStream.Position - 1}");
            }
        }

        private object?[] ReadValues(ClassMeta m)
        {
            var vals = new object?[m.Members.Length];
            for (int i = 0; i < vals.Length; i++)
            {
                if (m.Types != null && m.Types[i] == BinType.Primitive) vals[i] = ReadPrim((PrimType)m.Extra![i]!);
                else vals[i] = ReadRecord();
            }
            return vals;
        }

        private object? ReadPrim(PrimType t) => t switch
        {
            PrimType.Boolean => _br.ReadBoolean(),
            PrimType.Byte => _br.ReadByte(),
            PrimType.Char => ReadChar(),
            PrimType.Decimal => _br.ReadString(),
            PrimType.Double => _br.ReadDouble(),
            PrimType.Int16 => _br.ReadInt16(),
            PrimType.Int32 => _br.ReadInt32(),
            PrimType.Int64 => _br.ReadInt64(),
            PrimType.SByte => _br.ReadSByte(),
            PrimType.Single => _br.ReadSingle(),
            PrimType.TimeSpan => _br.ReadInt64(),
            PrimType.DateTime => _br.ReadInt64(),
            PrimType.UInt16 => _br.ReadUInt16(),
            PrimType.UInt32 => _br.ReadUInt32(),
            PrimType.UInt64 => _br.ReadUInt64(),
            PrimType.String => _br.ReadString(),
            PrimType.Null => null,
            _ => throw new InvalidDataException("Primitive " + t)
        };

        private char ReadChar()
        {
            byte b = _br.ReadByte();
            int len = b < 0x80 ? 1 : b < 0xE0 ? 2 : b < 0xF0 ? 3 : 4;
            var buf = new byte[len]; buf[0] = b;
            for (int i = 1; i < len; i++) buf[i] = _br.ReadByte();
            return Encoding.UTF8.GetString(buf)[0];
        }
    }
}

public static class NrbfWriter
{
    public static byte[] Write(NrbfDocument doc)
    {
        using var ms = new MemoryStream();
        using (var bw = new BinaryWriter(ms, Encoding.UTF8, true))
        {
            bw.Write((byte)0);
            bw.Write(doc.RootId); bw.Write(doc.HeaderId); bw.Write(doc.Major); bw.Write(doc.Minor);
            foreach (var n in doc.TopLevel) WriteRecord(bw, n);
        }
        return ms.ToArray();
    }

    private static void WriteRecord(BinaryWriter w, Node n)
    {
        if (n.Libraries != null)
            foreach (var l in n.Libraries) { w.Write((byte)12); w.Write(l.Id); w.Write(l.Name); }
        switch (n)
        {
            case ClassNode c:
                w.Write(c.RecordType);
                if (c.RecordType == 1) { w.Write(c.Id); w.Write(c.MetadataId); }
                else
                {
                    var m = c.Meta;
                    w.Write(c.Id); w.Write(m.Name); w.Write(m.Members.Length);
                    foreach (var s in m.Members) w.Write(s);
                    if (c.RecordType is 4 or 5)
                    {
                        foreach (var t in m.Types!) w.Write((byte)t);
                        for (int i = 0; i < m.Members.Length; i++) WriteExtra(w, m.Types[i], m.Extra![i]);
                    }
                    if (c.RecordType is 3 or 5) w.Write(m.LibraryId);
                }
                for (int i = 0; i < c.Values.Length; i++)
                {
                    if (c.Meta.Types != null && c.Meta.Types[i] == BinType.Primitive) WritePrim(w, (PrimType)c.Meta.Extra![i]!, c.Values[i]);
                    else WriteRecord(w, (Node)c.Values[i]!);
                }
                break;
            case StringNode s: w.Write((byte)6); w.Write(s.Id); w.Write(s.Value); break;
            case BinaryArrayNode a:
                w.Write((byte)7); w.Write(a.Id); w.Write(a.ArrayType); w.Write(a.Lengths.Length);
                foreach (var l in a.Lengths) w.Write(l);
                if (a.LowerBounds != null) foreach (var l in a.LowerBounds) w.Write(l);
                w.Write((byte)a.ItemType); WriteExtra(w, a.ItemType, a.Extra);
                foreach (var it in a.Items)
                {
                    if (a.ItemType == BinType.Primitive) WritePrim(w, (PrimType)a.Extra!, it);
                    else WriteRecord(w, (Node)it!);
                }
                break;
            case PrimTypedNode p: w.Write((byte)8); w.Write((byte)p.Type); WritePrim(w, p.Type, p.Value); break;
            case RefNode r: w.Write((byte)9); w.Write(r.IdRef); break;
            case NullNode: w.Write((byte)10); break;
            case EndNode: w.Write((byte)11); break;
            case NullMultipleNode nm:
                if (nm.Is256) { w.Write((byte)13); w.Write((byte)nm.Count); }
                else { w.Write((byte)14); w.Write(nm.Count); }
                break;
            case PrimArrayNode pa:
                w.Write((byte)15); w.Write(pa.Id); w.Write(pa.Items.Length); w.Write((byte)pa.Type);
                foreach (var it in pa.Items) WritePrim(w, pa.Type, it);
                break;
            case ObjArrayNode oa:
                w.Write(oa.RecordType); w.Write(oa.Id); w.Write(oa.Length);
                foreach (var it in oa.Items) WriteRecord(w, it);
                break;
            default: throw new InvalidOperationException(QCEditor.Core.Loc.T("Unbekannter Knoten ", "Unknown node ") + n.GetType().Name);
        }
    }

    private static void WriteExtra(BinaryWriter w, BinType t, object? e)
    {
        switch (t)
        {
            case BinType.Primitive: case BinType.PrimitiveArray: w.Write((byte)(PrimType)e!); break;
            case BinType.SystemClass: w.Write((string)e!); break;
            case BinType.Class: var (n, l) = ((string, int))e!; w.Write(n); w.Write(l); break;
        }
    }

    private static void WritePrim(BinaryWriter w, PrimType t, object? v)
    {
        switch (t)
        {
            case PrimType.Boolean: w.Write(Convert.ToBoolean(v)); break;
            case PrimType.Byte: w.Write(Convert.ToByte(v)); break;
            case PrimType.Char: w.Write(Encoding.UTF8.GetBytes(new[] { (char)v! })); break;
            case PrimType.Decimal: w.Write((string)v!); break;
            case PrimType.Double: w.Write(Convert.ToDouble(v)); break;
            case PrimType.Int16: w.Write(Convert.ToInt16(v)); break;
            case PrimType.Int32: w.Write(Convert.ToInt32(v)); break;
            case PrimType.Int64: case PrimType.TimeSpan: case PrimType.DateTime: w.Write(Convert.ToInt64(v)); break;
            case PrimType.SByte: w.Write(Convert.ToSByte(v)); break;
            case PrimType.Single: w.Write(Convert.ToSingle(v)); break;
            case PrimType.UInt16: w.Write(Convert.ToUInt16(v)); break;
            case PrimType.UInt32: w.Write(Convert.ToUInt32(v)); break;
            case PrimType.UInt64: w.Write(Convert.ToUInt64(v)); break;
            case PrimType.String: w.Write((string)v!); break;
            case PrimType.Null: break;
        }
    }
}

/// <summary>Plain-text tree dump, used for debugging / the raw view.</summary>
public static class NrbfDump
{
    public static string Dump(NrbfDocument doc, int maxDepth = 12, int maxItems = 40)
    {
        var sb = new StringBuilder();
        var seen = new HashSet<int>();
        DumpNode(doc, doc.Root, sb, 0, maxDepth, maxItems, seen);
        return sb.ToString();
    }

    private static void DumpNode(NrbfDocument doc, Node? n, StringBuilder sb, int d, int maxD, int maxI, HashSet<int> seen)
    {
        string ind = new(' ', d * 2);
        if (n is RefNode r) { var t = doc.Resolve(r); if (t is IHasId h && seen.Contains(h.Id)) { sb.Append($"-> #{r.IdRef}\n"); return; } n = t; }
        if (n is IHasId hid) seen.Add(hid.Id);
        switch (n)
        {
            case null: sb.Append("null\n"); break;
            case NullNode: sb.Append("null\n"); break;
            case StringNode s: sb.Append($"\"{s.Value}\"\n"); break;
            case PrimTypedNode p: sb.Append($"{p.Value} ({p.Type})\n"); break;
            case ClassNode c:
                sb.Append($"{c.Meta.Name} #{c.Id}\n");
                if (d >= maxD) { sb.Append(ind + "  …\n"); return; }
                for (int i = 0; i < c.Values.Length; i++)
                {
                    sb.Append(ind + "  " + c.Meta.Members[i] + " = ");
                    var v = c.Values[i];
                    if (v is Node nn) DumpNode(doc, nn, sb, d + 1, maxD, maxI, seen);
                    else sb.Append($"{v} ({c.Meta.Extra?[i]})\n");
                }
                break;
            case PrimArrayNode pa:
                sb.Append($"{pa.Type}[{pa.Items.Length}] {string.Join(", ", pa.Items.Take(maxI))}{(pa.Items.Length > maxI ? " …" : "")}\n");
                break;
            case ObjArrayNode oa:
                sb.Append($"object[{oa.Length}]\n");
                for (int i = 0; i < Math.Min(oa.Items.Count, maxI); i++) { sb.Append(ind + $"  [{i}] "); DumpNode(doc, oa.Items[i], sb, d + 1, maxD, maxI, seen); }
                break;
            case BinaryArrayNode ba:
                sb.Append($"{ba.ItemType}:{ba.Extra}[{string.Join(",", ba.Lengths)}]\n");
                for (int i = 0; i < Math.Min(ba.Items.Count, maxI); i++)
                {
                    sb.Append(ind + $"  [{i}] ");
                    if (ba.Items[i] is Node bn) DumpNode(doc, bn, sb, d + 1, maxD, maxI, seen); else sb.Append(ba.Items[i] + "\n");
                }
                if (ba.Items.Count > maxI) sb.Append(ind + $"  … ({ba.Items.Count})\n");
                break;
            case NullMultipleNode nm: sb.Append($"null x{nm.Count}\n"); break;
            default: sb.Append(n.GetType().Name + "\n"); break;
        }
    }
}
