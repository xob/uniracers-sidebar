using System;
using System.Drawing;

namespace UniracersSidebar
{
    // Headerless Uniracers (USA) offsets in the loaded cartridge. Only the
    // decoded bitmaps survive initialization, never a file or a ROM copy.
    internal static class RomArt
    {
        public static Bitmap Menu(Func<int, int, byte[]> read)
        {
            var palette = Palette(read(0x200e0, 16 * 2));
            var tiles = read(0x26ff8, 2 * 80 * 32);
            var strip = new Bitmap(36 * 16, 15);
            for (int x = 0; x < strip.Width; x++)
            {
                // The ROM shares 0 and O. Each character has two tiles per
                // row, with the lower halves 80 tiles after the upper halves.
                int glyph = x / 16;
                if (glyph == 24) glyph = 0;
                else if (glyph > 24) glyph--;
                for (int y = 0; y < strip.Height; y++)
                {
                    int tile = glyph * 2 + (x / 8) % 2 + (y / 8) * 80;
                    strip.SetPixel(x, y, palette[Pixel(tiles, tile, 4, x, y)]);
                }
            }
            return strip;
        }

        public static Bitmap Punctuation(Func<int, int, byte[]> read)
        {
            // Results headings mix 16-pixel letters with 8-pixel punctuation.
            // The small font's lower halves start 60 tiles after the upper ones.
            var palette = Palette(read(0x200e0, 16 * 2));
            var tiles = read(0x283f8, (60 + 6) * 32);
            int[] glyphs = { 0, 3, 5 }; // ! ' +
            var strip = new Bitmap(glyphs.Length * 8, 15);
            for (int x = 0; x < strip.Width; x++)
            for (int y = 0; y < strip.Height; y++)
            {
                int tile = glyphs[x / 8] + (y / 8) * 60;
                int ink = Pixel(tiles, tile, 4, x, y);
                // Use the heading's yellow ramp in place of black on black.
                if (ink >= 8 && ink <= 12) strip.SetPixel(x, y, palette[ink - 5]);
            }
            return strip;
        }

        public static Bitmap Logo(Func<int, int, byte[]> read)
        {
            var palette = Palette(read(0x20420, 256 * 2));
            var tiles = read(0x293f8, 241 * 64);
            var map = read(0x373b8, 32 * 10 * 2);
            var logo = new Bitmap(238, 75);
            for (int y = 0; y < logo.Height; y++)
            for (int x = 0; x < logo.Width; x++)
            {
                // Trim the transparent margin of the 32 x 10 title tilemap.
                int u = x + 10, v = y + 5;
                int tile = Word(map, (v / 8) * 32 + u / 8);
                if (tile <= 240) logo.SetPixel(x, y, palette[Pixel(tiles, tile, 8, u, v)]);
            }
            return logo;
        }

        private static int Word(byte[] data, int index) => data[2 * index] | data[2 * index + 1] << 8;

        private static int Pixel(byte[] tiles, int tile, int depth, int x, int y)
        {
            // SNES bitplanes come in pairs, two bytes per scanline per pair.
            int row = tile * depth * 8 + (y & 7) * 2;
            int shift = 7 - (x & 7);
            int index = 0;
            for (int plane = 0; plane < depth; plane++)
            {
                int bits = tiles[row + (plane / 2) * 16 + (plane & 1)];
                index |= ((bits >> shift) & 1) << plane;
            }
            return index;
        }

        private static Color[] Palette(byte[] data)
        {
            // Match the game's brightness level 14 before expanding 5-bit RGB.
            int Channel(int value)
            {
                int c = ((value & 31) * 14 + 7) / 15;
                return (c << 3) | (c >> 2);
            }

            var colors = new Color[data.Length / 2];
            for (int i = 1; i < colors.Length; i++) // index zero stays transparent
            {
                int rgb = Word(data, i);
                colors[i] = Color.FromArgb(Channel(rgb), Channel(rgb >> 5), Channel(rgb >> 10));
            }
            return colors;
        }
    }
}
