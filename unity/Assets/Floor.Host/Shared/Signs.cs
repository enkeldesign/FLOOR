namespace Floor.Host
{
    // One little enamel sign, drawn from the same strokes on a wall or in
    // the directory. Coordinates are on a 20×20 square, four per line.
    public static class Signs
    {
        static readonly int[] Colours = {
            0x255B58, 0x9E432B, 0x365782, 0x703F5D, 0x41662C, 0x285A76,
            0x844022, 0x514787, 0x186253, 0x974149, 0x63532C, 0x2F5771
        };
        static readonly int[][] Icons = {
            new[] { 3,14,9,5, 9,5,15,14, 11,9,14,6, 14,6,18,14, 3,14,17,14 }, // peaks
            new[] { 4,5,10,7, 10,7,16,5, 4,5,4,14, 4,14,10,16, 10,16,16,14, 16,14,16,5, 10,7,10,16 }, // book
            new[] { 10,3,10,17, 3,10,17,10, 5,5,15,15, 5,15,15,5 }, // star
            new[] { 4,6,4,14, 4,6,11,10, 11,10,4,14, 15,6,15,14 }, // film
            new[] { 4,13,10,4, 10,4,16,13, 4,13,16,13, 7,16,13,16 }, // lamp
            new[] { 3,12,17,12, 4,12,7,16, 7,16,13,16, 13,16,16,12, 10,9,10,3, 10,3,5,9, 10,3,15,9 }, // boat
            new[] { 10,3,5,11, 5,11,10,9, 10,9,15,11, 15,11,10,3, 10,9,10,17, 6,14,10,12, 10,12,14,14 }, // pine
            new[] { 4,9,4,11, 7,6,7,14, 10,3,10,17, 13,6,13,14, 16,9,16,11 } // wave
        };
        public static int Colour(int sign) => Colours[((sign - 1) * 5 + (sign - 1) / 8) % Colours.Length];
        public static int[] Lines(int sign) => Icons[(sign - 1) % Icons.Length];
    }
}
