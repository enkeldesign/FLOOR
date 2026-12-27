using System.Collections.Generic;

namespace Floor.Host
{
    // Geometry is in logical pixels, with an origin in the upper left. Text is
    // centred vertically, and its horizontal anchor is -1 left, 0 centre, 1 right.
    public interface ISurface
    {
        void Rect(float x, float y, float w, float h, int rgb, float opacity, float radius);
        void Oval(float x, float y, float w, float h, int rgb, float opacity);
        void Line(float x1, float y1, float x2, float y2, float thickness, int rgb, float opacity);
        void Text(string value, float x, float y, float size, int rgb, bool bold, int align);
    }

    public struct Hit
    {
        public float X, Y, W, H;
        public string Id, Label;
        public bool Selected;
    }
}
