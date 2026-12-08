using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using QCEditor.Core;
using QCEditor.Nrbf;

namespace QCEditor.UI.Pages;

/// <summary>Raw tree of the whole World.bin – every primitive value is editable.</summary>
public sealed class ExpertPage : PageBase
{
    public override string Glyph => "";
    public override string Title => Loc.T("Experten-Modus", "Expert mode");
    public override string Subtitle => Loc.T("Der komplette Objektbaum von World.bin. Jeder einzelne Wert lässt sich direkt bearbeiten – mit Vorsicht genießen.",
                                             "The complete object tree of World.bin. Every single value can be edited directly – handle with care.");

    private const int MaxChildren = 400;
    private static string _filter = "";

    public override UIElement Build(Session s)
    {
        var root = new StackPanel();
        var tree = new TreeView { Margin = new Thickness(0, 6, 0, 0) };
        var search = new TextBox { Width = 320, Text = _filter };
        var hint = Ui.Mute(Loc.T("Filtert die oberste Ebene von WorldSave", "Filters the top level of WorldSave"), 11).M(10, 0, 0, 0);

        void Fill()
        {
            tree.Items.Clear();
            var w = s.W.W;
            for (int i = 0; i < w.Values.Length; i++)
            {
                string name = w.Meta.Members[i];
                if (_filter.Length > 0 && !name.Contains(_filter, StringComparison.OrdinalIgnoreCase)) continue;
                tree.Items.Add(MemberItem(s, w, i));
            }
        }
        search.TextChanged += (_, _) => { _filter = search.Text.Trim(); Fill(); };
        Fill();

        root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Split(Ui.Row(Ui.Icon("", 14, Ui.R("TextMute")).M(0, 0, 10, 0), search, hint),
                     Ui.Chip("QuadrillionCarrots.WorldSave", Ui.AccentC, "")),
            Ui.Divider(14, 6),
            tree), new Thickness(16)).M(0, 14, 0, 0));
        root.Children.Add(Ui.Mute(Loc.T("Tipp: Enter übernimmt einen Wert. Typen werden automatisch eingehalten (z. B. Int32, Single, Boolean).",
                                        "Tip: Enter commits a value. Types are enforced automatically (e.g. Int32, Single, Boolean)."), 11.5, true).M(4, 10, 0, 0));
        return root;
    }

    // ---------------------------------------------------------------- items

    private static TreeViewItem MemberItem(Session s, ClassNode owner, int i)
    {
        string name = owner.Meta.Members[i];
        object v = owner.Values[i];
        if (owner.Meta.Types?[i] == BinType.Primitive)
        {
            var pt = (PrimType)owner.Meta.Extra![i]!;
            return Leaf(name, pt.ToString(), PrimEditor(s, pt, () => owner.Values[i], nv => owner.Values[i] = nv));
        }
        return NodeItem(s, name, v as Node);
    }

    private static TreeViewItem NodeItem(Session s, string name, Node raw)
    {
        var n = s.Doc.Resolve(raw);
        switch (n)
        {
            case null:
            case NullNode:
                return Leaf(name, "null", Ui.Mute("null", 12));
            case StringNode str:
                return Leaf(name, "String", StringEditor(s, str));
            case PrimTypedNode pt:
                return Leaf(name, pt.Type.ToString(), PrimEditor(s, pt.Type, () => pt.Value, nv => pt.Value = nv));
            case ClassNode c when c.Values.Length == 1 && c.Meta.Members[0] == "value__":
            {
                // boxed enum
                return Leaf(name, ShortType(c.TypeName), PrimEditor(s, (PrimType)c.Meta.Extra![0]!, () => c.Values[0], nv => c.Values[0] = nv));
            }
            case ClassNode c:
                return Branch(name, ShortType(c.TypeName) + $"  #{c.Id}", item =>
                {
                    for (int i = 0; i < c.Values.Length; i++) item.Items.Add(MemberItem(s, c, i));
                });
            case PrimArrayNode pa:
                return Branch(name, $"{pa.Type}[{pa.Items.Length}]", item =>
                {
                    for (int i = 0; i < Math.Min(pa.Items.Length, MaxChildren); i++)
                    {
                        int k = i;
                        item.Items.Add(Leaf($"[{k}]", pa.Type.ToString(), PrimEditor(s, pa.Type, () => pa.Items[k], nv => pa.Items[k] = nv)));
                    }
                    if (pa.Items.Length > MaxChildren) item.Items.Add(Leaf("…", "", Ui.Mute(Loc.T($"{pa.Items.Length - MaxChildren} weitere", $"{pa.Items.Length - MaxChildren} more"), 11)));
                });
            case ObjArrayNode oa:
                return Branch(name, $"object[{oa.Length}]", item => AddNodes(s, item, oa.Items));
            case BinaryArrayNode ba:
                return Branch(name, $"{ShortType(ba.Extra?.ToString() ?? ba.ItemType.ToString())}[{string.Join(",", ba.Lengths)}]", item =>
                {
                    if (ba.ItemType == BinType.Primitive)
                    {
                        var pt = (PrimType)ba.Extra!;
                        for (int i = 0; i < Math.Min(ba.Items.Count, MaxChildren); i++)
                        {
                            int k = i;
                            item.Items.Add(Leaf($"[{k}]", pt.ToString(), PrimEditor(s, pt, () => ba.Items[k], nv => ba.Items[k] = nv)));
                        }
                    }
                    else AddNodes(s, item, ba.Items.OfType<Node>().ToList());
                });
            default:
                return Leaf(name, n.GetType().Name, Ui.Mute("—", 12));
        }
    }

    private static void AddNodes(Session s, TreeViewItem item, List<Node> nodes)
    {
        int idx = 0, shown = 0;
        foreach (var n in nodes)
        {
            if (n is NullMultipleNode nm) { idx += nm.Count; continue; }
            if (shown++ >= MaxChildren) { item.Items.Add(Leaf("…", "", Ui.Mute(Loc.T("weitere Einträge ausgeblendet", "more entries hidden"), 11))); break; }
            var resolved = s.Doc.Resolve(n);
            string label = $"[{idx}]";
            if (resolved is ClassNode kv && kv.Has("key") && kv.Has("value"))
            {
                var key = s.Doc.Resolve(kv["key"]);
                label = key switch
                {
                    StringNode ks => ks.Value,
                    ClassNode ke when ke.Values.Length == 1 => ShortType(ke.TypeName) + "." + ke.Values[0],
                    _ => label
                };
                if (kv.PrimOf("value") is PrimType vt)
                    item.Items.Add(Leaf(label, vt.ToString(), PrimEditor(s, vt, () => kv["value"], nv => kv["value"] = nv)));
                else item.Items.Add(NodeItem(s, label, kv["value"] as Node));
            }
            else item.Items.Add(NodeItem(s, label, n));
            idx++;
        }
    }

    private static string ShortType(string t)
    {
        if (string.IsNullOrEmpty(t)) return "";
        t = System.Text.RegularExpressions.Regex.Replace(t, @", (Assembly-CSharp|mscorlib|System\.Core|System)[^\]]*", "");
        return t.Replace("System.Collections.Generic.", "").Replace("QuadrillionCarrots.", "").Replace("System.", "").Replace("`1", "").Replace("`2", "");
    }

    // ---------------------------------------------------------------- row visuals

    private static TreeViewItem Leaf(string name, string type, UIElement editor)
    {
        var head = Ui.Row(Ui.Text(name, 12.5).W(260), editor, Ui.Mute("  " + type, 10.5));
        return new TreeViewItem { Header = head };
    }

    private static TreeViewItem Branch(string name, string type, Action<TreeViewItem> fill)
    {
        var item = new TreeViewItem { Header = Ui.Row(Ui.Text(name, 12.5, Ui.R("Text"), FontWeights.SemiBold), Ui.Mute("   " + type, 10.5)) };
        item.Items.Add(new TreeViewItem { Header = Ui.Mute("…", 11) });
        bool loaded = false;
        item.Expanded += (_, e) =>
        {
            if (loaded || Ui.EventSource(e) != item) return;
            loaded = true;
            item.Items.Clear();
            fill(item);
        };
        return item;
    }

    private static UIElement PrimEditor(Session s, PrimType t, Func<object> get, Action<object> set)
    {
        if (t == PrimType.Boolean)
        {
            var cb = new CheckBox { IsChecked = get() is bool b && b };
            Ui.OnToggled(cb, v => { set(v); s.Changed(); });
            return cb;
        }
        string Show(object v) => v is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : v?.ToString() ?? "";
        var tb = new TextBox { Width = 220, Text = Show(get()), Padding = new Thickness(6, 2, 6, 2), FontFamily = Ui.Mono, FontSize = 12 };
        void Commit()
        {
            try
            {
                object nv = t is PrimType.String or PrimType.Char ? tb.Text : NrbfExt.ConvertPrim(t, double.Parse(tb.Text.Replace(',', '.'), CultureInfo.InvariantCulture));
                if (t is PrimType.Int64 or PrimType.UInt64 && long.TryParse(tb.Text, out var l)) nv = NrbfExt.ConvertPrim(t, l);
                if (Equals(nv, get())) return;
                set(nv);
                tb.Text = Show(nv);
                Ui.MarkError(tb, false);
                s.Changed();
            }
            catch { Ui.MarkError(tb, true); }
        }
        Ui.OnCommit(tb, Commit);
        return tb;
    }

    private static UIElement StringEditor(Session s, StringNode str)
    {
        var tb = new TextBox { Width = 320, Text = str.Value, Padding = new Thickness(6, 2, 6, 2), FontSize = 12 };
        Ui.OnCommit(tb, () => { if (tb.Text != str.Value) { str.Value = tb.Text; s.Changed(); } });
        return tb;
    }
}
