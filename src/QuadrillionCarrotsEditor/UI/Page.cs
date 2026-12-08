using System.Windows;
using QCEditor.Core;
using QCEditor.Nrbf;

namespace QCEditor.UI;

public sealed class Session
{
    public SaveSet Save { get; init; }
    public World W => Save?.World;
    public NrbfDocument Doc => W?.Doc;
    public Action<string, bool> ToastSink { get; init; }
    public Action RefreshSink { get; init; }

    public void Changed() => Save?.MarkDirty();
    public void Toast(string msg, bool error = false) => ToastSink?.Invoke(msg, error);
    public void Refresh() => RefreshSink?.Invoke();
}

public abstract class PageBase
{
    public abstract string Glyph { get; }
    public abstract string Title { get; }
    public abstract string Subtitle { get; }
    /// <summary>Which file the page needs: 0 = world, 1 = settings, 2 = achievements, -1 = none.</summary>
    public virtual int Needs => 0;
    public virtual bool Separator => false;
    public abstract UIElement Build(Session s);
}
