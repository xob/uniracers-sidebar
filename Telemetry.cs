using System;
using System.Collections.Generic;
using System.Linq;
using BizHawk.Emulation.Common;

namespace UniracersSidebar
{
    // The internal IDs alternate between columns on the tour menu.
    internal static class Courses
    {
        public static readonly string[] Tours =
            { "Crawler", "Jumper", "Shuffler", "Bounder", "Walker", "Runner", "Hopper", "Sprinter", "Hunter" };
        public static readonly string[] Names =
        {
            "Dragster", "Zoom Zoo", "Bowl", "Switcher", "Monster",
            "Wobble", "Twinpeak", "Skier", "Loopback", "Small Cut",
            "Looper", "MegaJump", "Jumps", "Flat Fun", "Infinity",
            "Last One", "Marathon", "Circle", "Plinkey", "Jumpover",
            "Dragrace", "Pingpong", "Hill Climb", "Hybrid", "Short Cut",
            "Down+Up", "Highroad", "Spine", "Boo!", "Fire Escape",
            "Wario Paint", "Crock", "Downer", "East", "Hairpin Hill",
            "Vertical", "Flash", "Little Dipper", "Fruitbat", "123 Jump",
            "Griller", "Two Loops", "Neon", "Hamster", "To and Fro'"
        };
        public static bool IsStunt(int id) => id % 5 == 2;
    }

    // A frame is sampled after its input. No emulator state or movie edits are needed to rewind.
    internal struct Sample
    {
        public int Track, XSpeed, ScreenX, Boost, Score, Read, Write;
        public string Current, Ring;
        public bool Visible;
        public int Waiting => (Write - Read - 1) & 31;

        public static Sample Capture(MemoryDomain ram, MemoryDomain cart)
        {
            int Byte(int a) => ram.PeekByte(a);
            int Word(int a) => Byte(a) | Byte(a + 1) << 8;
            int id = Byte(0xce);
            // Course ID and bike registers survive on menus. Check the gameplay stack and countdown.
            if (id >= Courses.Names.Length || Word(0x1fb) != 0xbc43 || Word(0x1f7) != 0x9a2e ||
                Word(0x1f4) != 0xcc65 || Word(0x11bb) > (Courses.IsStunt(id) ? 0x101 : 0xf7))
                return new Sample { Track = -1 };

            // Shortest signed distance across the horizontal seam, including off-screen positions.
            int x = (short)(Word(0x411) - Word(0x419));
            int mask = Word(0xd49), half = (mask + 1) / 2;
            bool reverse = Word(0x33b) != 0; // facing saved on ascent
            var ring = new char[32];
            for (int i = 0; i < 32; i++) ring[i] = (char)Byte(0xcbb + i);
            return new Sample
            {
                Track = id, XSpeed = (short)Word(0x4b7), Boost = Word(0x11cf),
                ScreenX = mask == 0 ? x : ((x + half) & mask) - half,
                Current = Byte(0x545) == 0 ? "-" : Combo(Byte(0x42f), Byte(reverse ? 0x11fd : 0x11f9),
                    Byte(reverse ? 0x11f9 : 0x11fd), Byte(0xd27) / 2, Byte(0x42b)),
                Score = cart.PeekByte(0x7bb) | cart.PeekByte(0x7bc) << 8,
                Read = Byte(0xce1) & 31, Write = Byte(0xce3) & 31, Ring = new string(ring),
                Visible = Word(0xc9f) > 0 && Word(0x3e9) == 0
            };
        }

        private static string Combo(int table, int flips, int rolls, int twists, int z)
        {
            string Tier(int n, string letter) => n == 0 ? "" : n == 1 ? letter : Math.Min(n, 4) + letter;
            string name = (table > 0 ? "Tt" : "") + Tier(flips, "F") + Tier(rolls, "R")
                + Tier(twists, "T") + Tier(z, "Z");
            return name.Length == 0 ? "-" : name;
        }
    }

    internal sealed class Telemetry
    {
        // P1 message IDs, in ring order. Non-trick messages still occupy a slot.
        private static readonly string[] Names =
            { "", "R","2R","3R","4R", "F","2F","3F","4F", "T","2T","3T","4T", "","","", "H","Tt", "Z","2Z","3Z","4Z" };
        private static readonly int[] Bonuses =
            { 0, 128,152,176,200, 176,200,224,248, 128,152,176,200, 0,0,0, 152,152, 128,152,176,200 };
        private static int Bonus(int id) => id < Bonuses.Length ? Bonuses[id] : 0;

        internal sealed class Trick
        {
            public readonly string Name;
            public readonly int Boost;
            public readonly List<Trick> Combo;
            public int? Credit;
            public Trick(int id, List<Trick> combo)
            {
                Name = Names[id];
                Boost = Bonus(id);
                Combo = combo;
            }
        }

        private readonly Trick?[] _slots = new Trick?[32];
        public const int FadeFrames = 9;
        public int ShownTrack = -1, Visibility = FadeFrames;
        public Sample Bike;
        public int Pending, Age;
        public int? Drain;
        public List<Trick>? Last;
        public Trick? Paying;
        public bool Active;
        public string LastName => Last == null ? "-" : string.Concat(Last.OrderBy(p =>
            p.Name == "Tt" ? -1 : "FRTZ".IndexOf(p.Name.Last())).Select(p => p.Name));

        public void Observe(Sample s, int? previousTrack)
        {
            // Start fully visible on attach or on an uncached seek.
            if (previousTrack == null) ShownTrack = s.Track;
            if (Visibility > 0 && ((ShownTrack < 0) != (s.Track < 0) ||
                Courses.IsStunt(ShownTrack) != Courses.IsStunt(s.Track)))
            {
                if (--Visibility == 0) ShownTrack = s.Track;
            }
            else
            {
                ShownTrack = s.Track;
                Visibility = Math.Min(FadeFrames, Visibility + 1);
            }
            if (s.Track < 0) return; // hold the final readings for the fade

            Pending = 0;
            for (int i = 1; i <= s.Waiting; i++)
                Pending += Bonus(s.Ring[(s.Read + i) & 31]);

            if (s.Track != previousTrack)
            {
                // A snapshot gives pending IDs, but no landing boundaries or past credits.
                Array.Clear(_slots, 0, 32);
                Last = null;
                Paying = null;
                Active = false;
                Drain = null;
                Bike = s;
                return;
            }

            Age++;
            List<Trick>? landing = null;
            for (int i = Bike.Write; i != s.Write; i = (i + 1) & 31)
            {
                int id = s.Ring[i];
                _slots[i] = null;
                if (Bonus(id) == 0) continue;
                if (landing == null || id == 16 || landing[0].Name == "H")
                    landing = new List<Trick>();
                var trick = new Trick(id, landing);
                landing.Add(trick);
                _slots[i] = trick;
                Last = landing;
                Age = 0;
            }

            // Score advances on races too. A zero-point message pays no boost.
            // A payment can still belong to a landing before Last.
            int delivered = 0;
            for (int i = Bike.Read; i != s.Read;)
            {
                i = (i + 1) & 31;
                Active = false;
                int bonus = Bonus(s.Ring[i]);
                if (bonus == 0) continue;
                int points = Math.Max(0, s.Score - Bike.Score);
                int boost = points > 0 ? bonus : 0;
                delivered += boost;
                Paying = _slots[i];
                Active = Paying != null;
                if (Paying != null) Paying.Credit = Courses.IsStunt(s.Track) ? points : boost;
            }
            Active &= s.Visible;
            Drain = Math.Max(0, Bike.Boost + delivered - s.Boost);
            Bike = s;
        }
    }

    // Keep a bounded run of consecutive observations. Rebuild only on a seek,
    // never reapply an award or age a flash on repeated updates while paused.
    internal sealed class Timeline
    {
        private readonly Sample[] _history = new Sample[2048];
        private int _first, _last = -1;
        public Telemetry State { get; private set; } = new Telemetry();

        public void Show(int frame, Sample sample)
        {
            int index = frame % _history.Length;
            if (frame == _last && sample.Equals(_history[index])) return;
            if (frame != _last + 1 || _last < 0)
            {
                if (frame < _first || frame > _last || !sample.Equals(_history[index]))
                    _first = frame;
                State = new Telemetry();
                for (int i = _first; i < frame; i++) Append(i, _history[i % _history.Length]);
            }
            Append(frame, sample);
            _history[index] = sample;
            _last = frame;
            _first = Math.Max(_first, frame - _history.Length + 1);
        }

        private void Append(int frame, Sample sample) =>
            State.Observe(sample, frame == _first ? null : _history[(frame - 1) % _history.Length].Track);
    }
}
