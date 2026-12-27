using System;
using System.Runtime.InteropServices.JavaScript;
using Floor.Host;

namespace Floor.Web;

// One interop call per frame, even when the tower contains thousands of shapes.
// Every command is eight numbers. Text runs are sent in draw order separately.
internal sealed partial class Drawing : ISurface
{
    double[] commands = new double[8 * 1024];
    string[] text = new string[64];
    int length, labels;
    bool enabled;

    [JSImport("paint", "floor")]
    static partial void Paint([JSMarshalAs<JSType.MemoryView>] Span<double> values, string[] strings);

    public void Begin(bool showPicture)
    {
        Array.Clear(text, 0, labels);
        length = labels = 0;
        enabled = showPicture;
    }

    public void Flush() => Paint(commands.AsSpan(0, length), text);

    void Add(int kind, float x, float y, float w, float h, int color, float alpha, float extra)
    {
        if (!enabled) return;
        if (length == commands.Length) Array.Resize(ref commands, length * 2);
        commands[length++] = kind;
        commands[length++] = x;
        commands[length++] = y;
        commands[length++] = w;
        commands[length++] = h;
        commands[length++] = color;
        commands[length++] = alpha;
        commands[length++] = extra;
    }

    public void Rect(float x, float y, float w, float h, int rgb, float opacity, float radius)
        => Add(0, x, y, w, h, rgb, opacity, radius);
    public void Oval(float x, float y, float w, float h, int rgb, float opacity)
        => Add(1, x, y, w, h, rgb, opacity, 0);
    public void Line(float x1, float y1, float x2, float y2, float thickness, int rgb, float opacity)
        => Add(2, x1, y1, x2, y2, rgb, opacity, thickness);

    public void Text(string value, float x, float y, float size, int rgb, bool bold, int align)
    {
        if (!enabled) return;
        if (labels == text.Length) Array.Resize(ref text, labels * 2);
        text[labels++] = value;
        Add(3, x, y, size, align, rgb, 1, bold ? 1 : 0);
    }
}
