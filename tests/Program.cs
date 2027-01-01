using System;
using System.Drawing;
using UniracersSidebar;

internal static class Program
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Main()
    {
        CheckRomArt();
        CheckMovieFooter();
        foreach (int course in new[] { 0, 2 })
        {
            var frames = new Timeline();
            var ring = new char[32];
            var sample = new Sample { Track = course, Read = 30, Write = 31, Ring = new string(ring), Boost = 300 };
            // Run beyond the history capacity, then land across the ring seam.
            for (int i = 0; i < 2100; i++) frames.Show(i, sample);
            ring[31] = (char)1;
            ring[0] = (char)5;
            sample.Ring = new string(ring);
            sample.Write = 1;
            frames.Show(2100, sample);
            Check(frames.State.LastName == "FR" && frames.State.Pending == 304, "Wrapped landing");

            sample.Read = 31;
            sample.Score = 3;
            sample.Visible = true;
            sample.Boost += 128 - 16;
            var paid = sample;
            frames.Show(2101, paid);
            frames.Show(2101, paid);
            Check(frames.State.Age == 1 && frames.State.Drain == 16, "Paused refresh");
            Check(frames.State.Paying?.Credit == (course == 2 ? 3 : 128), "Points vs boost");

            ring[1] = (char)16;
            sample.Ring = new string(ring);
            sample.Write = 2;
            sample.Read = 0;
            frames.Show(2102, sample);
            Check(frames.State.LastName == "H" && frames.State.Paying?.Name == "F" &&
                frames.State.Paying.Credit == 0, "Earlier landing still paying, zero credit");
            sample.Read = 1;
            frames.Show(2103, sample);
            ring[2] = (char)14;
            sample.Ring = new string(ring);
            sample.Write = 3;
            sample.Read = 2;
            frames.Show(2104, sample);
            Check(!frames.State.Active && frames.State.Paying?.Name == "H", "Keep payout after non-trick");

            frames.Show(2101, paid);
            Check(frames.State.LastName == "FR" && frames.State.Paying?.Combo[1].Credit == null &&
                frames.State.Active && frames.State.Pending == 176, "Rewind must undo future credit");
            frames.Show(3000, paid);
            Check(frames.State.Pending == 176 && frames.State.Drain == null && frames.State.Last == null,
                "Unseen state must not invent a landing");
        }
        Console.WriteLine("Sidebar checks passed.");
    }

    private static void CheckMovieFooter()
    {
        using var painter = new SidebarPainter((offset, length) => new byte[length]);
        using var panel = new Bitmap(480, 1080);
        using var graphics = Graphics.FromImage(panel);
        var state = new Telemetry();
        foreach (int? row in new int?[] { null, -1, 0, 101, null })
        {
            graphics.Clear(Color.Black);
            painter.Draw(graphics, panel.Size, state, Buttons.B, row);
            bool divider = false, text = false;
            for (int y = 1000; y < panel.Height; y++)
            for (int x = 0; x < panel.Width; x++)
            {
                if (panel.GetPixel(x, y).ToArgb() == Color.Black.ToArgb()) continue;
                if (y < 1010) divider = true;
                else text = true;
            }
            Check(divider == row.HasValue && text == row.HasValue, "Movie-only footer and divider");
        }
    }

    private static void CheckRomArt()
    {
        // Synthetic tiles exercise the same offsets without a ROM or screenshots.
        var data = new byte[0x38000];
        byte[] Read(int offset, int length)
        {
            var bytes = new byte[length];
            Array.Copy(data, offset, bytes, 0, length);
            return bytes;
        }

        data[0x200e0 + 8 * 2] = 31;
        data[0x26ff8 + 17] = 0x80; // plane 3, top left of 0
        data[0x26ff8 + (80 + 49) * 32 + 17] = 0x01; // lower right tile of P
        using var menu = RomArt.Menu(Read);
        Check(menu.GetPixel(0, 0).R == 239 && menu.GetPixel(24 * 16, 0).R == 239, "0 and O share tiles");
        Check(menu.GetPixel(25 * 16 + 15, 8).R == 239 && menu.GetPixel(1, 0).A == 0, "Menu layout");

        // Mark opposite corners of ! and substitute blue for the heading's
        // yellow to distinguish the menu glyph from the system font.
        data[0x200e0 + 3 * 2 + 1] = 0x7c;
        data[0x283f8 + 17] = 0x80;
        data[0x283f8 + 60 * 32 + 17 + 6 * 2] = 0x01;
        using var painter = new SidebarPainter(Read);
        using var panel = new Bitmap(480, 1080);
        using var graphics = Graphics.FromImage(panel);
        var state = new Telemetry
        {
            ShownTrack = Array.IndexOf(Courses.Names, "Boo!"),
            Bike = new Sample { Current = "-" }
        };
        painter.Draw(graphics, panel.Size, state, 0, null);
        // Three 45-pixel letters and one 22-pixel mark, centered on the panel.
        Check(panel.GetPixel(297, 58).B == 239 && panel.GetPixel(316, 100).B == 239,
            "Boo! uses both halves of the narrow menu glyph");

        data[0x20420 + 129 * 2 + 1] = 0x7c;
        data[0x373b8 + 2] = 5;
        int row = 0x293f8 + 5 * 64 + 5 * 2;
        data[row] = data[row + 49] = 0x20; // planes 0 and 7 at title pixel (10, 5)
        using var logo = RomArt.Logo(Read);
        Check(logo.GetPixel(0, 0).B == 239 && logo.GetPixel(0, 1).A == 0, "Logo map, crop and palette");
    }
}
