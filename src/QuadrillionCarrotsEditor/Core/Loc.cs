namespace QCEditor.Core;

/// <summary>Tiny two-language helper. English is the main language, German switchable at runtime.</summary>
public static class Loc
{
    public static bool En { get; private set; }
    public static event Action Changed;

    public static void Set(bool english)
    {
        if (En == english) return;
        En = english;
        Changed?.Invoke();
    }

    /// <summary>Pick the German or English text.</summary>
    public static string T(string de, string en) => En ? en : de;

    public static readonly System.Globalization.CultureInfo Culture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
    public static System.Globalization.CultureInfo Cur => En ? System.Globalization.CultureInfo.GetCultureInfo("en-US") : Culture;

    public static string N(double v, int dec = 0) => v.ToString("N" + dec, Cur);

    /// <summary>Big-number formatter with game-flavoured suffixes up to quadrillion.</summary>
    public static string Short(double v)
    {
        string[] de = { "", " Tsd.", " Mio.", " Mrd.", " Bio.", " Brd." };
        string[] en = { "", "K", "M", "B", "T", "Qa" };
        int i = 0; double a = Math.Abs(v);
        while (a >= 1000 && i < 5) { a /= 1000; v /= 1000; i++; }
        return v.ToString(i == 0 ? "N0" : "0.##", Cur) + (En ? en[i] : de[i]);
    }

    public static string Duration(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} min" : $"{t.Minutes} min {t.Seconds:00} s";
    }
}
