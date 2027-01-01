using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;

namespace UniracersSidebar
{
    [Flags]
    internal enum Buttons
    {
        B = 1, Y = 2, Select = 4, Start = 8, Up = 16, Down = 32, Left = 64, Right = 128,
        A = 256, X = 512, L = 1024, R = 2048
    }

    internal sealed class SidebarPainter : IDisposable
    {
        private Graphics _g = null!;
        private Telemetry _state = null!;
        private const int FooterTop = 1000;
        private readonly Bitmap _pad, _tiles, _punctuation, _logo;
        private readonly Font _label = new Font("Segoe UI", 24, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _small = Mono(29), _medium = Mono(36), _large = Mono(48);
        private readonly StringFormat _format = new StringFormat(StringFormat.GenericTypographic)
        {
            LineAlignment = StringAlignment.Center
        };
        private static readonly Color Cyan = Color.FromArgb(66, 233, 245);
        private static readonly Color Purple = Color.FromArgb(187, 152, 255);
        private static readonly Color Muted = Color.FromArgb(168, 184, 205);
        private static readonly Color Rail = Color.FromArgb(40, 50, 66);
        private static readonly Color Yellow = Color.FromArgb(255, 212, 56);
        private static readonly Color Orange = Color.FromArgb(255, 117, 59);
        private static readonly Color White = Color.White;

        public SidebarPainter(Func<int, int, byte[]> readRom)
        {
            using var stream = typeof(SidebarPainter).Assembly.GetManifestResourceStream("UniracersSidebar.snes.png");
            using var image = new Bitmap(stream);
            _pad = new Bitmap(image);
            _tiles = RomArt.Menu(readRom);
            _punctuation = RomArt.Punctuation(readRom);
            _logo = RomArt.Logo(readRom);
        }

        private static Font Mono(int px) => new Font("Consolas", px, FontStyle.Bold, GraphicsUnit.Pixel);

        public void Dispose()
        {
            _pad.Dispose();
            _tiles.Dispose();
            _punctuation.Dispose();
            _logo.Dispose();
            _label.Dispose();
            _small.Dispose();
            _medium.Dispose();
            _large.Dispose();
            _format.Dispose();
        }

        public void Draw(Graphics graphics, Size size, Telemetry state, Buttons mask, int? movieRow)
        {
            _state = state;
            _g = graphics;
            var saved = _g.Save();
            float scale = Math.Min(size.Width / 480f, size.Height / 1080f);
            _g.TranslateTransform((size.Width - 480 * scale) / 2, (size.Height - 1080 * scale) / 2);
            _g.ScaleTransform(scale, scale);
            _g.SmoothingMode = SmoothingMode.AntiAlias;
            _g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            _g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            _g.PixelOffsetMode = PixelOffsetMode.Half;
            int track = state.ShownTrack;
            if (track >= 0)
            {
                Title(Courses.Tours[track / 5], 24, 21);
                Title(Courses.Names[track], 57, 45);
                Controller(mask, 116);
                Divider(351);
                Motion();
                Divider(572);
                Boost(Courses.IsStunt(track));
                Divider(748);
                Stunts(Courses.IsStunt(track));
            }
            else
            {
                _g.DrawImage(_logo, 43, 302, 394, 124);
                Controller(mask, 495);
            }
            if (state.Visibility < Telemetry.FadeFrames)
            {
                double t = (double)state.Visibility / Telemetry.FadeFrames;
                double opacity = t * t * (3 - 2 * t);
                Rect(0, 0, 480, FooterTop, Color.FromArgb((int)Math.Round(255 * (1 - opacity)), Color.Black));
            }
            if (movieRow is int row)
            {
                Divider(FooterTop);
                Label("MOVIE FRAME", 1037);
                Right(row < 0 ? "-" : row.ToString("N0"), _medium, White, 1037);
            }
            _g.Restore(saved);
        }

        private void Text(string value, Font font, Color color, int x, int y,
            StringAlignment align = StringAlignment.Center)
        {
            using var brush = new SolidBrush(color);
            _format.Alignment = align;
            _g.DrawString(value, font, brush, x, y, _format);
        }

        private void Right(string value, Font font, Color color, int y) =>
            Text(value, font, color, 446, y, StringAlignment.Far);

        private void Label(string value, int y) =>
            Text(value, _label, Muted, 34, y, StringAlignment.Near);

        private void Rect(int x, int y, int width, int height, Color color)
        {
            if (width <= 0) return;
            using var brush = new SolidBrush(color);
            _g.FillRectangle(brush, x, y, width, height);
        }

        private void Divider(int y) => Rect(34, y, 412, 2, Rail);

        private void Title(string name, int top, int size)
        {
            const string alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            const string marks = "!'+";
            name = name.ToUpperInvariant();
            int narrow = name.Count(ch => marks.IndexOf(ch) >= 0);
            int step = Math.Min(size, 434 * 2 / (2 * name.Length - narrow));
            int width = (name.Length - narrow) * step + narrow * (step / 2);
            int x = (480 - width) / 2;
            _g.InterpolationMode = InterpolationMode.NearestNeighbor;
            foreach (char ch in name)
            {
                int mark = marks.IndexOf(ch);
                if (mark >= 0)
                {
                    _g.DrawImage(_punctuation, new Rectangle(x, top, step / 2, step), 8 * mark, 0, 8, 15, GraphicsUnit.Pixel);
                    x += step / 2;
                    continue;
                }
                int tile = alphabet.IndexOf(ch);
                if (tile >= 0)
                    _g.DrawImage(_tiles, new Rectangle(x, top, step, step), 16 * tile, 0, 16, 15, GraphicsUnit.Pixel);
                else if (ch != ' ')
                    Text(ch.ToString(), _medium, Yellow, x + step / 2, top + step / 2);
                x += step;
            }
            _g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        }

        // NintendoSpy default SNES skin, in its original 240 x 121 coordinates.
        // https://github.com/jaburns/NintendoSpy/tree/eaa649e9ba9029fa9451585d53dd73c0170bf816/skins/snes-default
        private void Controller(Buttons mask, int top)
        {
            var save = _g.Save();
            _g.TranslateTransform(24, top);
            _g.ScaleTransform(1.8f, 1.8f);
            _g.DrawImage(_pad, 0, 0, 240, 121);
            using var red = new SolidBrush(Color.FromArgb(255, 28, 35));
            using var line = new Pen(red, 6) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            void Dot(Buttons button, int x, int y, int radius)
            {
                if ((mask & button) == 0) return;
                // Keep a pressed A distinguishable from the red plastic.
                int rim = radius + 2;
                _g.FillEllipse(Brushes.White, x - rim, y - rim, 2 * rim, 2 * rim);
                _g.FillEllipse(red, x - radius, y - radius, 2 * radius, 2 * radius);
            }
            Dot(Buttons.Up, 54, 49, 7);
            Dot(Buttons.Down, 54, 77, 7);
            Dot(Buttons.Left, 40, 63, 7);
            Dot(Buttons.Right, 68, 63, 7);
            Dot(Buttons.A, 208, 63, 10);
            Dot(Buttons.B, 186, 80, 10);
            Dot(Buttons.X, 186, 45, 10);
            Dot(Buttons.Y, 164, 63, 10);
            if ((mask & Buttons.Select) != 0) _g.DrawLine(line, 94, 75, 104, 66);
            if ((mask & Buttons.Start) != 0) _g.DrawLine(line, 119, 75, 129, 66);
            if ((mask & Buttons.L) != 0) _g.DrawBezier(line, 34, 19, 48, 12, 58, 14, 78, 14);
            if ((mask & Buttons.R) != 0) _g.DrawBezier(line, 162, 14, 182, 14, 192, 12, 205, 19);
            _g.Restore(save);
        }

        private void Motion()
        {
            var bike = _state.Bike;
            int speed = Math.Abs((int)bike.XSpeed);
            Label("SPEED", 397);
            Right(speed.ToString(), _large, White, 397);
            Rect(34, 435, 412, 13, Rail);
            Rect(34, 435, 412 * Math.Min(speed, 640) / 640, 13, Cyan);
            Rect(34 + 412 * 512 / 640, 430, 4, 23, White);

            int x = bike.ScreenX;
            bool left = bike.XSpeed < 0;
            bool outside = x < 0 || x > 255;
            // After a reversal the extra drain can persist for a few frames.
            bool fast = _state.Drain >= 16 || (left ? x < 16 : x >= 176);
            Color zone = outside ? Orange : fast ? Yellow : Color.FromArgb(85, 236, 157);
            Label("SCREEN X", 497);
            Right(x.ToString(), _large, zone, 497);
            Rect(34, 535, 412, 9, Rail);
            int boundary = 34 + 412 * (left ? 16 : 176) / 256;
            Rect(left ? 34 : boundary, 535, left ? boundary - 34 : 446 - boundary, 9, Color.FromArgb(146, 111, 26));
            using var brush = new SolidBrush(zone);
            if (outside)
            {
                int edge = x < 0 ? 26 : 454, inner = x < 0 ? 49 : 431;
                _g.FillPolygon(brush, new[] { new Point(edge, 540), new Point(inner, 525), new Point(inner, 555) });
            }
            else _g.FillEllipse(brush, 34 + x * 412 / 255 - 12, 527, 25, 25);
        }

        private void Boost(bool timed)
        {
            int available = _state.Bike.Boost;
            int total = available + _state.Pending;
            // Keep the scale stable across deliveries. The number is uncapped.
            const int scale = 6144;
            Label("BOOST", 616);
            Right(available.ToString("N0"), _large, Cyan, 616);
            Rect(34, 653, 412, 15, Rail);
            Rect(34, 653, 412 * Math.Min(total, scale) / scale, 15, Purple);
            Rect(34, 653, 412 * Math.Min(available, scale) / scale, 15, Cyan);
            Label("Queued", 705);
            Text("+" + _state.Pending, _small, Purple, 131, 705, StringAlignment.Near);
            Text(timed ? "Messages" : "Drain", _label, Muted, 264, 705, StringAlignment.Near);
            Right(timed ? _state.Bike.Waiting.ToString() : _state.Drain.HasValue ? _state.Drain + "/f" : "-", _small, White, 705);
        }

        private void Stunts(bool timed)
        {
            Label("CURRENT", 787);
            Right(_state.Bike.Current, _medium, White, 787);
            Label("LAST STUNT", 840);
            // Independent of takeoff. Keep the full landing flash across the
            // next jump, then leave the confirmed combo visible.
            var last = _state.Last;
            Color color = _state.Age < 18 && _state.Age % 9 < 5 ? Yellow : Cyan;
            Right(_state.LastName, _medium, color, 840);
            var parts = _state.Paying?.Combo ?? last;
            if (parts == null) return;
            Label(timed ? "POINTS" : "BOOST PAID", 901);
            Text("+" + parts.Sum(t => t.Credit ?? 0), _medium, White, 34, 953, StringAlignment.Near);
            int width = Math.Min(87, 278 / parts.Count);
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                bool active = part == _state.Paying && _state.Active;
                int x = 446 - (parts.Count - i) * width + width / 2;
                var ink = active ? Color.Black : part.Credit.HasValue ? White : Purple;
                if (active) Rect(x - width / 2 + 2, 881, width - 4, 96, Cyan);
                Text(part.Name, _small, ink, x, 905);
                Text(part.Credit?.ToString() ?? (timed ? "-" : part.Boost.ToString()), _small, ink, x, 950);
            }
        }
    }
}
