using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using BizHawk.Client.Common;
using BizHawk.Client.EmuHawk;
using BizHawk.Common;
using BizHawk.Emulation.Common;

namespace UniracersSidebar
{
    [ExternalTool("Uniracers Sidebar", Description = "P1 inputs, speed, boost and stunt payments for Uniracers (USA)")]
    [ExternalToolApplicability.SingleRom("SNES", SidebarForm.Usa)]
    public sealed class SidebarForm : ToolFormBase, IExternalToolForm
    {
        [RequiredService] public IEmulator Emulator { get; set; } = null!;
        [RequiredService] public IMemoryDomains MemoryDomains { get; set; } = null!;
        protected override string WindowTitleStatic => "Uniracers Sidebar";

        internal const string Usa = "CB249CF7301BDD985E6FE4BC4C942BF4F86D7D83";
        private bool Supported => Emulator?.SystemId == "SNES" &&
            string.Equals(Game?.Hash, Usa, StringComparison.OrdinalIgnoreCase);
        private static readonly Buttons[] Keys = (Buttons[])Enum.GetValues(typeof(Buttons));
        private static readonly string[] Names = Keys.Select(key => "P1 " + key).ToArray();
        private SidebarPainter? _painter;
        private Timeline _timeline = new Timeline();
        private IMovie? _movie;
        private Buttons _pad;
        private int _frame = -1;
        private string? _error;

        public SidebarForm()
        {
            BackColor = Color.Black;
            DoubleBuffered = true;
            ResizeRedraw = true;
            MinimumSize = new Size(200, 440);
            ClientSize = new Size(320, 720);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // BizHawk supplies the main window as owner. Keep the sidebar
            // movable, and start beside the picture when the desktop allows.
            if (Owner == null || StartPosition == FormStartPosition.Manual) return;
            var area = Screen.FromControl(Owner).WorkingArea;
            int trim = Height - ClientSize.Height;
            int height = Math.Min(area.Height, Math.Max(MinimumSize.Height, Owner.Height)) - trim;
            ClientSize = new Size(height * 4 / 9, height);
            int x = Owner.Right + Width <= area.Right ? Owner.Right : Owner.Left - Width;
            if (x >= area.Left)
                Location = new Point(x, Math.Max(area.Top, Math.Min(Owner.Top, area.Bottom - Height)));
        }

        // SingleRom gates the Tools menu. Direct launches and switching games
        // with the tool already open also need to respect the cartridge check.
        protected override void SetVisibleCore(bool value) => base.SetVisibleCore(value && Supported);

        public override void Restart()
        {
            _painter?.Dispose();
            _painter = null;
            _timeline = new Timeline();
            _frame = -1;
            _pad = 0;
            _movie = null;
            if (!Supported)
            {
                if (IsHandleCreated) Close();
                return;
            }
            var rom = MemoryDomains?["CARTROM"];
            if (rom != null && rom.Size == 0x200000)
            {
                _painter = new SidebarPainter((start, length) =>
                {
                    var data = new byte[length];
                    rom.BulkPeekByte(((long)start).RangeToExclusive(start + length), data);
                    return data;
                });
            }
            RefreshFrame();
        }

        protected override void GeneralUpdate() => RefreshFrame();
        protected override void UpdateAfter() => RefreshFrame();
        protected override void FastUpdateAfter() => RefreshFrame();

        internal static Buttons ReadPad(IController? controller)
        {
            Buttons pad = 0;
            if (controller != null)
                for (int i = 0; i < Keys.Length; i++)
                    if (controller.IsPressed(Names[i])) pad |= Keys[i];
            return pad;
        }

        private void RefreshFrame()
        {
            if (!Supported)
            {
                if (IsHandleCreated) Close();
                return;
            }
            if (MemoryDomains == null || MovieSession == null) return;
            Invalidate();
            MemoryDomain? Find(string name) => MemoryDomains.Has(name) ? MemoryDomains[name] : null;
            var ram = Find("WRAM");
            var cart = Find("CARTRAM") ?? Find("CartRAM") ?? Find("SRAM");
            if (_painter == null || ram == null || ram.Size <= 0x11fe || cart == null || cart.Size <= 0x7bc)
            {
                _error = "Missing cartridge ROM or RAM.\nUse the BSNESv115+ core.";
                return;
            }
            _error = null;
            int frame = Emulator.Frame;
            var movie = MovieSession.Movie;
            if (movie != null && !movie.IsActive()) movie = null;
            if (movie != _movie)
            {
                _timeline = new Timeline();
                _movie = movie;
                _frame = -1;
            }

            // At state N the picture follows input N-1. A paused refresh must
            // never replace that input with the buttons currently held down.
            if (movie != null && frame > 0 && frame <= movie.InputLogLength)
                _pad = ReadPad(movie.GetInputState(frame - 1));
            else if (frame != _frame)
                _pad = frame == _frame + 1 && frame > 0 ? ReadPad(InputManager.ControllerOutput) : 0;
            _frame = frame;
            _timeline.Show(frame, Sample.Capture(ram, cart));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_error != null)
                TextRenderer.DrawText(e.Graphics, _error, Font, ClientRectangle, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            else if (ClientSize.Width > 0 && ClientSize.Height > 0)
                _painter?.Draw(e.Graphics, ClientSize, _timeline.State, _pad, _movie == null ? null : _frame - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _painter?.Dispose();
            base.Dispose(disposing);
        }
    }
}
