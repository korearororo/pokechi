using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Pokechi Desktop")]
[assembly: System.Reflection.AssemblyDescription("A desktop Pokemon companion that grows while you type")]
[assembly: System.Reflection.AssemblyCompany("Pokechi Desktop")]
[assembly: System.Reflection.AssemblyProduct("Pokechi Desktop")]
[assembly: System.Reflection.AssemblyVersion("2.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.1.0.0")]

namespace PokechiDesktop
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool created;
            using (var mutex = new Mutex(true, "PokechiDesktop.SingleInstance", out created))
            {
                if (!created) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new PetWindow());
            }
        }
    }

    internal sealed class PetState
    {
        public int Stage;
        public int Xp;
        public long Total;
        public int Line;
        public int Discovered;
        public int CanGain = 1;
        public int HatchStage = 1;
        public readonly int[] LineStages = new int[3];
        public readonly int[] LineXps = new int[3];
        public string ActiveKey = "";
        public string HatchKey = "";
        public string ActivePath = "";
        public bool ActiveShiny;
        public bool HatchShiny;
        public bool AutoReroll;
        public bool AutoRerollPending;
        public readonly HashSet<string> DiscoveredKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> ShinyKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, PokemonProgress> Progress = new Dictionary<string, PokemonProgress>(StringComparer.OrdinalIgnoreCase);
        private bool legacySave;
        public int Left = -1;
        public int Top = -1;

        public static PetState Load(string path, PokemonCatalog catalog)
        {
            var state = new PetState();
            if (!File.Exists(path))
            {
                string[] starters = { "bulbasaur", "charmander", "squirtle", "chikorita", "cyndaquil", "totodile", "treecko", "torchic", "mudkip", "turtwig", "chimchar", "piplup" };
                state.HatchKey = starters[new Random().Next(starters.Length)];
                state.HatchShiny = catalog.RollShiny();
                state.ActivePath = catalog.PickPath(state.HatchKey, null).Id;
                return state;
            }
            try
            {
                foreach (var line in File.ReadAllLines(path))
                {
                    var parts = line.Split(new[] { '=' }, 2);
                    if (parts.Length != 2) continue;
                    switch (parts[0])
                    {
                        case "activeKey": state.ActiveKey = parts[1]; continue;
                        case "hatchKey": state.HatchKey = parts[1]; continue;
                        case "activePath": state.ActivePath = parts[1]; continue;
                        case "discoveredKeys":
                            foreach (string key in parts[1].Split(',')) if (catalog.Get(key) != null) state.DiscoveredKeys.Add(key);
                            continue;
                        case "shinyKeys":
                            foreach (string key in parts[1].Split(',')) if (catalog.Get(key) != null) state.ShinyKeys.Add(key);
                            continue;
                        case "progress":
                            var fields = parts[1].Split(';');
                            int progressXp;
                            if ((fields.Length == 3 || fields.Length == 4) && catalog.GetPath(fields[0]) != null && catalog.Get(fields[1]) != null && int.TryParse(fields[2], out progressXp))
                                state.Progress[fields[0]] = new PokemonProgress { Key = fields[1], Xp = Math.Max(0, progressXp), IsShiny = fields.Length == 4 && fields[3] == "1" };
                            continue;
                    }
                    long value;
                    if (!long.TryParse(parts[1], out value)) continue;
                    switch (parts[0])
                    {
                        case "stage": state.Stage = (int)value; break;
                        case "activeShiny": state.ActiveShiny = value == 1; break;
                        case "hatchShiny": state.HatchShiny = value == 1; break;
                        case "autoReroll": state.AutoReroll = value == 1; break;
                        case "autoRerollPending": state.AutoRerollPending = value == 1; break;
                        case "xp": state.Xp = (int)value; break;
                        case "total": state.Total = value; break;
                        case "line": state.Line = (int)value; break;
                        case "discovered": state.Discovered = (int)value; break;
                        case "canGain": state.CanGain = (int)value; break;
                        case "hatchStage": state.HatchStage = (int)value; break;
                        case "line0stage": state.LineStages[0] = (int)value; break;
                        case "line1stage": state.LineStages[1] = (int)value; break;
                        case "line2stage": state.LineStages[2] = (int)value; break;
                        case "line0xp": state.LineXps[0] = (int)value; break;
                        case "line1xp": state.LineXps[1] = (int)value; break;
                        case "line2xp": state.LineXps[2] = (int)value; break;
                        case "left": state.Left = (int)value; break;
                        case "top": state.Top = (int)value; break;
                    }
                }
            }
            catch { }
            state.Stage = Math.Max(0, Math.Min(3, state.Stage));
            state.Line = Math.Max(0, Math.Min(2, state.Line));
            state.HatchStage = Math.Max(1, Math.Min(3, state.HatchStage));
            string[][] oldLines = { new[] { "bulbasaur", "ivysaur", "venusaur" }, new[] { "charmander", "charmeleon", "charizard" }, new[] { "squirtle", "wartortle", "blastoise" } };
            if (string.IsNullOrEmpty(state.ActivePath))
            {
                state.legacySave = true;
                for (int line = 0; line < 3; line++)
                {
                    for (int stage = 0; stage < 3; stage++)
                        if ((state.Discovered & (1 << (line * 3 + stage))) != 0) state.DiscoveredKeys.Add(oldLines[line][stage]);
                    if (state.LineStages[line] > 0)
                    {
                        int level = Math.Min(3, state.LineStages[line]);
                        var raisedPath = catalog.PickPath(oldLines[line][level - 1], null);
                        state.Progress[raisedPath.Id] = new PokemonProgress { Key = oldLines[line][level - 1], Xp = Math.Max(0, state.LineXps[line]) };
                    }
                }
                if (state.Stage > 0)
                {
                    state.ActiveKey = oldLines[state.Line][state.Stage - 1];
                    for (int stage = 0; stage < state.Stage; stage++) state.DiscoveredKeys.Add(oldLines[state.Line][stage]);
                    state.ActivePath = catalog.PickPath(state.ActiveKey, null).Id;
                    if (state.CanGain != 0)
                        state.Progress[state.ActivePath] = new PokemonProgress { Key = state.ActiveKey, Xp = Math.Max(0, state.Xp) };
                }
                else
                {
                    state.HatchKey = oldLines[state.Line][state.HatchStage - 1];
                    state.ActivePath = catalog.PickPath(state.HatchKey, null).Id;
                }
            }
            if (catalog.GetPath(state.ActivePath) == null) throw new InvalidDataException("Invalid saved evolution path.");
            if (state.Stage > 0 && catalog.Get(state.ActiveKey) == null) throw new InvalidDataException("Invalid saved Pokemon.");
            if (state.Stage > 0 && state.ActiveShiny) state.ShinyKeys.Add(state.ActiveKey);
            return state;
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (legacySave && File.Exists(path) && !File.Exists(path + ".legacy.bak")) File.Copy(path, path + ".legacy.bak");
            var temp = path + ".tmp";
            var lines = new List<string> {
                "stage=" + Stage, "xp=" + Xp, "total=" + Total,
                "activeKey=" + ActiveKey, "hatchKey=" + HatchKey, "activePath=" + ActivePath,
                "activeShiny=" + (ActiveShiny ? 1 : 0), "hatchShiny=" + (HatchShiny ? 1 : 0),
                "autoReroll=" + (AutoReroll ? 1 : 0), "autoRerollPending=" + (AutoRerollPending ? 1 : 0),
                "canGain=" + CanGain, "discoveredKeys=" + string.Join(",", DiscoveredKeys),
                "shinyKeys=" + string.Join(",", ShinyKeys),
                "left=" + Left, "top=" + Top
            };
            foreach (var item in Progress) lines.Add("progress=" + item.Key + ";" + item.Value.Key + ";" + item.Value.Xp + ";" + (item.Value.IsShiny ? 1 : 0));
            File.WriteAllLines(temp, lines);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            legacySave = false;
        }
    }

    internal sealed class PokemonProgress
    {
        public string Key;
        public int Xp;
        public bool IsShiny;
    }

    internal sealed class KeyboardHook : IDisposable
    {
        private const int WhKeyboardLl = 13;
        private const int WmKeyDown = 0x0100;
        private const int WmSysKeyDown = 0x0104;
        private readonly HookProc callback;
        private IntPtr hook;
        public event Action Typed;

        public KeyboardHook()
        {
            callback = OnKeyboard;
            using (var process = Process.GetCurrentProcess())
            using (var module = process.MainModule)
                hook = SetWindowsHookEx(WhKeyboardLl, callback, GetModuleHandle(module.ModuleName), 0);
            if (hook == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
        }

        private IntPtr OnKeyboard(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0 && (message == (IntPtr)WmKeyDown || message == (IntPtr)WmSysKeyDown))
            {
                int vk = Marshal.ReadInt32(data);
                if (IsTypingKey(vk) && Typed != null) Typed();
            }
            return CallNextHookEx(hook, code, message, data);
        }

        private static bool IsTypingKey(int key)
        {
            if ((key >= 0x30 && key <= 0x5A) || (key >= 0x60 && key <= 0x6F) ||
                (key >= 0xBA && key <= 0xE2)) return true;
            return key == 0x08 || key == 0x09 || key == 0x0D || key == 0x20 || key == 0x2E;
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }

        private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc callback, IntPtr module, uint threadId);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] private static extern IntPtr GetModuleHandle(string name);
    }

    internal sealed class PixelPictureBox : PictureBox
    {
        public bool FlipHorizontal { get; set; }

        public PixelPictureBox()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            if (!FlipHorizontal) { base.OnPaint(e); return; }
            var saved = e.Graphics.Save();
            e.Graphics.TranslateTransform(Width, 0);
            e.Graphics.ScaleTransform(-1, 1);
            base.OnPaint(e);
            e.Graphics.Restore(saved);
        }
    }

    internal sealed class ShinySparkles
    {
        private const int LifetimeMs = 1400;
        private readonly DateTime startedAt;
        private readonly Spark[] sparks = new Spark[18];
        private static readonly Color[] colors = {
            Color.FromArgb(255, 237, 145), Color.FromArgb(255, 255, 225),
            Color.FromArgb(161, 240, 255), Color.FromArgb(255, 188, 233)
        };

        private struct Spark
        {
            public float X;
            public float Y;
            public int Delay;
            public int Size;
            public int Color;
        }

        public ShinySparkles(Random random, DateTime now)
        {
            startedAt = now;
            for (int i = 0; i < sparks.Length; i++)
            {
                double angle = i * Math.PI * 2 / sparks.Length + random.NextDouble() * 0.28;
                sparks[i] = new Spark {
                    X = (float)(Math.Cos(angle) * (25 + random.Next(0, 15))),
                    Y = (float)(Math.Sin(angle) * (15 + random.Next(0, 12))),
                    Delay = random.Next(0, 370),
                    Size = random.Next(0, 3),
                    Color = i % colors.Length
                };
            }
        }

        public bool IsActive(DateTime now) { return (now - startedAt).TotalMilliseconds < LifetimeMs; }

        public void Draw(Graphics graphics, Point center, DateTime now)
        {
            int elapsed = (int)(now - startedAt).TotalMilliseconds;
            if (elapsed < 0 || elapsed >= LifetimeMs) return;
            SmoothingMode smoothing = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.None;
            foreach (Spark spark in sparks)
            {
                float progress = (elapsed - spark.Delay) / 900f;
                if (progress < 0 || progress >= 1) continue;
                int x = (int)Math.Round(center.X + spark.X * (0.75f + progress * 0.35f));
                int y = (int)Math.Round(center.Y + spark.Y * (0.75f + progress * 0.35f) - progress * 8);
                int arm = progress > 0.72f ? 1 : spark.Size + 2;
                Color tint = colors[spark.Color];
                // Opaque pixels avoid magenta fringes against this form's TransparencyKey.
                using (var brush = new SolidBrush(tint))
                {
                    graphics.FillRectangle(brush, x, y - arm, 1, arm * 2 + 1);
                    graphics.FillRectangle(brush, x - arm, y, arm * 2 + 1, 1);
                    if (spark.Size == 2)
                    {
                        graphics.FillRectangle(brush, x - 2, y - 2, 1, 1);
                        graphics.FillRectangle(brush, x + 2, y - 2, 1, 1);
                        graphics.FillRectangle(brush, x - 2, y + 2, 1, 1);
                        graphics.FillRectangle(brush, x + 2, y + 2, 1, 1);
                    }
                }
            }
            graphics.SmoothingMode = smoothing;
        }
    }

    internal sealed class PetActionButton : Button
    {
        private string glyph;
        internal string Glyph { get { return glyph; } set { glyph = value; Invalidate(); } }
        private bool hovered;
        private bool pressed;

        public PetActionButton(string glyph)
        {
            this.glyph = glyph;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Size = new Size(24, 24);
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnMouseCaptureChanged(EventArgs e) { pressed = false; Invalidate(); base.OnMouseCaptureChanged(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) pressed = true; Invalidate(); base.OnKeyDown(e); }
        protected override void OnKeyUp(KeyEventArgs e) { pressed = false; Invalidate(); base.OnKeyUp(e); }
        protected override void OnLostFocus(EventArgs e) { pressed = false; Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e) { Draw(e.Graphics, ClientRectangle, glyph, hovered, pressed && (hovered || Focused), Enabled, Focused && ShowFocusCues); }

        internal static void Draw(Graphics graphics, Rectangle bounds, string glyph, bool hovered, bool pressed, bool enabled, bool focused)
        {
            var saved = graphics.Save();
            graphics.TranslateTransform(bounds.X, bounds.Y);
            if (glyph.StartsWith("자동"))
            {
                bool on = glyph == "자동 ON";
                using (var fill = new SolidBrush(!enabled ? Color.FromArgb(42, 49, 59) : on ? Color.FromArgb(33, 88, 87) : Color.FromArgb(34, 46, 63))) graphics.FillRectangle(fill, 0, 0, bounds.Width, bounds.Height);
                using (var border = new Pen(hovered || on ? Color.FromArgb(143, 225, 201) : Color.FromArgb(113, 137, 160))) graphics.DrawRectangle(border, 0, 0, bounds.Width - 1, bounds.Height - 1);
                using (var font = new Font("Malgun Gothic", 7f, FontStyle.Bold))
                using (var autoInk = new SolidBrush(Color.White))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    graphics.DrawString(glyph, font, autoInk, new RectangleF(1, pressed ? 1 : 0, bounds.Width - 2, bounds.Height - 1), format);
                if (focused) ControlPaint.DrawFocusRectangle(graphics, new Rectangle(2, 2, bounds.Width - 4, bounds.Height - 4));
                graphics.Restore(saved);
                return;
            }
            graphics.ScaleTransform(bounds.Width / 24f, bounds.Height / 24f);
            graphics.SmoothingMode = SmoothingMode.None;
            Color top = !enabled ? Color.FromArgb(48, 55, 65) : pressed ? Color.FromArgb(32, 53, 72) : hovered ? Color.FromArgb(89, 128, 154) : Color.FromArgb(65, 87, 112);
            using (var background = new SolidBrush(Color.FromArgb(20, 29, 42))) graphics.FillRectangle(background, 0, 0, 24, 24);
            using (var fill = new LinearGradientBrush(new Rectangle(1, 1, 22, 22), top, Color.FromArgb(27, 38, 54), 90f)) graphics.FillRectangle(fill, 1, 1, 22, 22);
            using (var border = new Pen(enabled && hovered ? Color.FromArgb(178, 222, 236) : Color.FromArgb(113, 137, 160))) graphics.DrawRectangle(border, 1, 1, 21, 21);
            using (var shine = new Pen(Color.FromArgb(pressed ? 45 : 115, 220, 239, 255))) graphics.DrawLine(shine, 3, 3, 20, 3);
            if (pressed) graphics.TranslateTransform(0, 1);
            Color ink = enabled ? Color.FromArgb(240, 248, 255) : Color.FromArgb(118, 128, 139);
            if (glyph == "ball")
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var red = new SolidBrush(enabled ? Color.FromArgb(239, 91, 97) : Color.FromArgb(124, 106, 111)))
                using (var white = new SolidBrush(ink))
                using (var dark = new Pen(Color.FromArgb(22, 30, 42), 1.5f))
                {
                    graphics.FillPie(red, 5, 5, 14, 14, 180, 180);
                    graphics.FillPie(white, 5, 5, 14, 14, 0, 180);
                    graphics.DrawEllipse(dark, 5, 5, 14, 14);
                    graphics.DrawLine(dark, 5, 12, 19, 12);
                    graphics.FillEllipse(white, 10, 10, 4, 4);
                    graphics.DrawEllipse(dark, 10, 10, 4, 4);
                }
            }
            else
            {
                using (var brush = new SolidBrush(ink))
                {
                    graphics.FillRectangle(brush, 7, 11, 10, 2);
                    if (glyph == "+") graphics.FillRectangle(brush, 11, 7, 2, 10);
                }
            }
            if (focused) ControlPaint.DrawFocusRectangle(graphics, new Rectangle(3, 3, 18, 18), ink, Color.FromArgb(27, 38, 54));
            graphics.Restore(saved);
        }
    }

    internal static class LegendaryFrameRenderer
    {
        private static readonly string[] arceusForms = {
            "arceus", "arceus_bug", "arceus_dark", "arceus_dragon", "arceus_electric",
            "arceus_fairy", "arceus_fighting", "arceus_fire", "arceus_flying",
            "arceus_ghost", "arceus_grass", "arceus_ground", "arceus_ice",
            "arceus_poison", "arceus_psychic", "arceus_rock", "arceus_steel", "arceus_water"
        };

        internal static bool HasArceusReward(ISet<string> discovered)
        {
            return discovered != null && arceusForms.All(discovered.Contains);
        }

        internal static bool TryDraw(Graphics graphics, Rectangle card, PokemonSpecies species)
        {
            return TryDraw(graphics, card, species, false);
        }

        internal static bool TryDraw(Graphics graphics, Rectangle card, PokemonSpecies species, bool arceusReward)
        {
            if (species != null && species.Number == 493 && arceusReward)
            {
                DrawArceusReward(graphics, card);
                return true;
            }
            if (species == null || !string.Equals(species.Key, "articuno", StringComparison.OrdinalIgnoreCase)) return false;
            var oldSmoothing = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                using (var outer = Chamfer(card, 6))
                using (var inner = Chamfer(Rectangle.Inflate(card, -4, -4), 4))
                using (var ring = new GraphicsPath(FillMode.Alternate))
                using (var metal = new LinearGradientBrush(card, Color.White, Color.DarkSlateGray, LinearGradientMode.ForwardDiagonal))
                using (var seam = new Pen(Color.FromArgb(225, 22, 47, 62), 1f))
                {
                    ring.AddPath(outer, false);
                    ring.AddPath(inner, false);
                    metal.InterpolationColors = new ColorBlend {
                        Colors = new[] {
                            Color.FromArgb(237, 248, 251), Color.FromArgb(158, 204, 223),
                            Color.FromArgb(67, 105, 125), Color.FromArgb(39, 66, 82),
                            Color.FromArgb(147, 193, 214), Color.FromArgb(225, 240, 247)
                        },
                        Positions = new[] { 0f, .18f, .37f, .60f, .82f, 1f }
                    };
                    graphics.FillPath(metal, ring);
                    graphics.DrawPath(seam, inner);
                }
                var cap = new[] {
                    new Point(card.X + 115, card.Y), new Point(card.X + 133, card.Y),
                    new Point(card.X + 129, card.Y + 6), new Point(card.X + 119, card.Y + 6)
                };
                using (var typeMetal = new LinearGradientBrush(new Rectangle(card.X + 115, card.Y, 18, 6),
                    Color.FromArgb(128, 217, 231), Color.FromArgb(143, 169, 204), LinearGradientMode.Horizontal))
                using (var capEdge = new Pen(Color.FromArgb(217, 239, 247), 1f))
                using (var rivet = new SolidBrush(Color.FromArgb(215, 235, 243)))
                {
                    graphics.FillPolygon(typeMetal, cap);
                    graphics.DrawPolygon(capEdge, cap);
                    graphics.FillPolygon(rivet, Diamond(card.X + 9, card.Y + 9));
                    graphics.FillPolygon(rivet, Diamond(card.Right - 10, card.Bottom - 10));
                }
                return true;
            }
            finally { graphics.SmoothingMode = oldSmoothing; }
        }

        private static void DrawArceusReward(Graphics graphics, Rectangle card)
        {
            var oldSmoothing = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                using (var outer = Chamfer(card, 6))
                using (var inner = Chamfer(Rectangle.Inflate(card, -5, -5), 4))
                using (var ring = new GraphicsPath(FillMode.Alternate))
                using (var platinum = new LinearGradientBrush(card, Color.White, Color.Gray, LinearGradientMode.ForwardDiagonal))
                using (var prism = new LinearGradientBrush(card, Color.White, Color.White, LinearGradientMode.Horizontal))
                using (var outerEdge = new Pen(Color.FromArgb(241, 246, 242), 1f))
                using (var innerEdge = new Pen(Color.FromArgb(112, 123, 139), 1f))
                {
                    ring.AddPath(outer, false);
                    ring.AddPath(inner, false);
                    platinum.InterpolationColors = new ColorBlend {
                        Colors = new[] {
                            Color.FromArgb(242, 243, 237), Color.FromArgb(155, 170, 178),
                            Color.FromArgb(232, 237, 232), Color.FromArgb(99, 116, 129),
                            Color.FromArgb(219, 218, 207), Color.FromArgb(241, 237, 224)
                        },
                        Positions = new[] { 0f, .17f, .35f, .58f, .78f, 1f }
                    };
                    graphics.FillPath(platinum, ring);
                    prism.InterpolationColors = new ColorBlend {
                        Colors = new[] {
                            Color.FromArgb(78, 159, 207, 219), Color.FromArgb(70, 230, 192, 147),
                            Color.FromArgb(76, 201, 166, 221), Color.FromArgb(72, 155, 203, 165),
                            Color.FromArgb(76, 224, 169, 174), Color.FromArgb(74, 175, 192, 227)
                        },
                        Positions = new[] { 0f, .18f, .4f, .61f, .82f, 1f }
                    };
                    graphics.FillPath(prism, ring);
                    graphics.DrawPath(outerEdge, outer);
                    graphics.DrawPath(innerEdge, inner);
                }
                var opal = new[] {
                    new Point(card.X + 119, card.Y), new Point(card.X + 129, card.Y),
                    new Point(card.X + 132, card.Y + 3), new Point(card.X + 124, card.Y + 8),
                    new Point(card.X + 116, card.Y + 3)
                };
                using (var stone = new LinearGradientBrush(new Rectangle(card.X + 116, card.Y, 16, 8),
                    Color.FromArgb(186, 232, 228), Color.FromArgb(226, 210, 233), LinearGradientMode.Horizontal))
                using (var facet = new Pen(Color.FromArgb(243, 241, 227), 1f))
                {
                    graphics.FillPolygon(stone, opal);
                    graphics.DrawPolygon(facet, opal);
                }
            }
            finally { graphics.SmoothingMode = oldSmoothing; }
        }

        private static GraphicsPath Chamfer(Rectangle bounds, int cut)
        {
            int right = bounds.Right - 1;
            int bottom = bounds.Bottom - 1;
            var path = new GraphicsPath();
            path.AddPolygon(new[] {
                new Point(bounds.Left + cut, bounds.Top), new Point(right - cut, bounds.Top),
                new Point(right, bounds.Top + cut), new Point(right, bottom - cut),
                new Point(right - cut, bottom), new Point(bounds.Left + cut, bottom),
                new Point(bounds.Left, bottom - cut), new Point(bounds.Left, bounds.Top + cut)
            });
            return path;
        }

        private static Point[] Diamond(int x, int y)
        {
            return new[] { new Point(x, y - 2), new Point(x + 2, y), new Point(x, y + 2), new Point(x - 2, y) };
        }
    }

    internal sealed class PetWindow : Form
    {
        private readonly string basePath = AppDomain.CurrentDomain.BaseDirectory;
        private readonly string statePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pokechi", "state.txt");
        private readonly PokemonCatalog catalog;
        private readonly int[] required = { 500, 1000, 2000, 0 };
        private readonly PixelPictureBox sprite = new PixelPictureBox();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly Image[] cardThemes = new Image[5];
        private readonly System.Windows.Forms.Timer saveTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer walkTimer = new System.Windows.Forms.Timer();
        private KeyboardHook keyboard;
        private PetState state;
        private PokedexWindow pokedex;
        private bool dirty;
        private bool dragging;
        private Point dragStart;
        private int walkDirection = 1;
        private readonly Random motionRandom = new Random();
        private DateTime nextIdleAt;
        private DateTime walkAgainAt;
        private bool isIdle;
        private ShinySparkles shinySparkles;
        private static readonly Rectangle newPokemonButtonBounds = new Rectangle(178, 10, 24, 24);
        private static readonly Rectangle dexButtonBounds = new Rectangle(203, 10, 24, 24);
        private static readonly Rectangle minimizeButtonBounds = new Rectangle(228, 10, 24, 24);
        private readonly ToolTip actionToolTip = new ToolTip();
        private PetActionButton autoRerollButton;
        private DateTime? autoRerollAt;
        private bool choosingNewPokemon;
        internal const int AutoRerollDelaySeconds = 5;

        public PetWindow() : this(AppDomain.CurrentDomain.BaseDirectory, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pokechi", "state.txt"), true) { }

        internal PetWindow(string assetRoot, string savePath, bool enableKeyboard)
        {
            basePath = assetRoot;
            statePath = savePath;
            catalog = new PokemonCatalog(basePath);
            state = PetState.Load(statePath, catalog);
            LoadCardThemes();
            Text = "Pokechi";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            ClientSize = new Size(260, 142);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Fuchsia;
            TransparencyKey = Color.Fuchsia;
            TopMost = true;
            ShowInTaskbar = true;
            DoubleBuffered = true;
            Location = ValidLocation(state.Left, state.Top) ? new Point(state.Left, state.Top) : DefaultLocation();

            sprite.Size = new Size(50, 50);
            sprite.Location = new Point(105, 85);
            sprite.SizeMode = PictureBoxSizeMode.Zoom;
            sprite.BackColor = Color.Transparent;
            Controls.Add(sprite);
            AddActionButton(newPokemonButtonBounds, "+", "새 포켓몬", ResetPokemon);
            AddActionButton(dexButtonBounds, "ball", "도감 열기", ShowPokedex);
            AddActionButton(minimizeButtonBounds, "−", "최소화", HideToTray);
            autoRerollButton = new PetActionButton("자동 OFF") { Bounds = new Rectangle(182, 36, 66, 17), TabIndex = 4 };
            autoRerollButton.Click += delegate { ToggleAutoReroll(); };
            Controls.Add(autoRerollButton);
            UpdateAutoRerollButton();
            if (state.AutoRerollPending) ScheduleAutoReroll(DateTime.UtcNow);

            MouseDown += BeginDrag;
            MouseMove += MoveDrag;
            MouseUp += EndDrag;
            sprite.MouseDown += BeginDrag;
            sprite.MouseMove += MoveDrag;
            sprite.MouseUp += EndDrag;

            var menu = new ContextMenuStrip();
            menu.Items.Add("보이기 / 숨기기", null, delegate { ToggleVisible(); });
            menu.Items.Add("도감 열기", null, delegate { ShowPokedex(); });
            var always = new ToolStripMenuItem("항상 위에 표시") { Checked = true, CheckOnClick = true };
            always.CheckedChanged += delegate { TopMost = always.Checked; };
            menu.Items.Add(always);
            var startup = new ToolStripMenuItem("Windows 시작 시 실행") { Checked = IsStartupEnabled(), CheckOnClick = true };
            startup.CheckedChanged += delegate { SetStartup(startup.Checked); };
            menu.Items.Add(startup);
            menu.Items.Add("새 포켓몬", null, delegate { ResetPokemon(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("종료", null, delegate { Close(); });

            tray.Text = "Pokechi - 모든 앱의 타이핑에 반응 중";
            tray.Icon = (Icon)Icon.Clone();
            tray.ContextMenuStrip = menu;
            ContextMenuStrip = menu;
            tray.Visible = true;
            tray.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) RestoreWindow(); };

            saveTimer.Interval = 1000;
            saveTimer.Tick += delegate { ProcessAutoReroll(DateTime.UtcNow); if (dirty) SaveState(); };
            saveTimer.Start();
            walkTimer.Interval = 45;
            walkTimer.Tick += delegate { WalkStep(); };
            walkTimer.Start();
            UpdateSprite();
            if (enableKeyboard)
            {
                keyboard = new KeyboardHook();
                keyboard.Typed += OnTyped;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            PokemonSpecies activeSpecies = state.Stage == 0 ? null : catalog.Get(state.ActiveKey);
            int theme = activeSpecies == null ? 0 : activeSpecies.Generation;
            string name = activeSpecies == null ? "알이 부화하는 중" : (state.ActiveShiny ? "★ " : "") + activeSpecies.Name;
            string stageText = state.Stage == 0 ? "알" : "성장 " + state.Stage + "단계";
            bool canEvolve = state.Stage == 0 || state.Stage < catalog.GetPath(state.ActivePath).Keys.Length;
            float ratio = state.CanGain == 0 || !canEvolve ? 1f : Math.Min(1f, state.Xp / (float)required[state.Stage]);
            string progressLabel = state.CanGain == 0 ? "감상 중" : (!canEvolve ? "성장 완료" : state.Xp + " / " + required[state.Stage]);
            DrawInfoCard(e.Graphics, cardThemes[theme], name, state.ActiveShiny, stageText, state.Total, ratio, progressLabel,
                activeSpecies, LegendaryFrameRenderer.HasArceusReward(state.DiscoveredKeys));
            if (shinySparkles != null)
                shinySparkles.Draw(e.Graphics, new Point(sprite.Left + sprite.Width / 2, sprite.Top + sprite.Height / 2), DateTime.UtcNow);
        }

        internal static void DrawInfoCard(Graphics graphics, Image theme, string name, bool shiny, string stageText, long total, float ratio, string progressLabel)
        {
            DrawInfoCard(graphics, theme, name, shiny, stageText, total, ratio, progressLabel, null);
        }

        internal static void DrawInfoCard(Graphics graphics, Image theme, string name, bool shiny, string stageText, long total, float ratio, string progressLabel, PokemonSpecies species)
        {
            DrawInfoCard(graphics, theme, name, shiny, stageText, total, ratio, progressLabel, species, false);
        }

        internal static void DrawInfoCard(Graphics graphics, Image theme, string name, bool shiny, string stageText, long total, float ratio, string progressLabel, PokemonSpecies species, bool arceusReward)
        {
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            var card = new Rectangle(5, 5, 248, 74);
            if (theme != null)
            {
                var previousInterpolation = graphics.InterpolationMode;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(theme, card);
                graphics.InterpolationMode = previousInterpolation;
                using (var shade = new SolidBrush(Color.FromArgb(150, 9, 13, 24))) graphics.FillRectangle(shade, card);
            }
            else
            {
                using (var brush = new SolidBrush(Color.FromArgb(255, 18, 23, 36))) graphics.FillRectangle(brush, card);
                using (var pen = new Pen(Color.FromArgb(255, 83, 102, 135), 2)) graphics.DrawRectangle(pen, card);
                using (var brush = new SolidBrush(Color.FromArgb(255, 239, 83))) graphics.FillRectangle(brush, 5, 5, 5, 74);
            }
            if (!LegendaryFrameRenderer.TryDraw(graphics, card, species, arceusReward))
            {
                using (var outerBorder = new Pen(Color.FromArgb(37, 49, 66)))
                using (var innerBorder = new Pen(Color.FromArgb(130, 151, 174)))
                {
                    graphics.DrawRectangle(outerBorder, card.X, card.Y, card.Width - 1, card.Height - 1);
                    graphics.DrawRectangle(innerBorder, card.X + 1, card.Y + 1, card.Width - 3, card.Height - 3);
                }
            }
            using (var title = new Font("Malgun Gothic", name.Length > 11 ? 8f : 10.5f, FontStyle.Bold))
            using (var small = new Font("Malgun Gothic", 7.5f, FontStyle.Bold))
            using (var white = new SolidBrush(Color.White))
            using (var shinyGold = new SolidBrush(Color.FromArgb(255, 219, 93)))
            using (var gray = new SolidBrush(Color.FromArgb(174, 188, 211)))
            {
                using (var format = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    graphics.DrawString(name, title, shiny ? shinyGold : white, new RectangleF(19, 11, 156, 25), format);
                using (var format = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    graphics.DrawString(stageText + " · 누적 " + total.ToString("N0"), small, gray, new RectangleF(20, 38, 159, 16), format);
            }
            DrawPixelButton(graphics, newPokemonButtonBounds, "+");
            DrawPokedexButton(graphics, dexButtonBounds);
            DrawPixelButton(graphics, minimizeButtonBounds, "−");
            PetActionButton.Draw(graphics, new Rectangle(182, 36, 66, 17), "자동 OFF", false, false, true, false);
            var bar = new Rectangle(20, 55, 218, 9);
            using (var track = new SolidBrush(Color.FromArgb(255, 8, 11, 19))) graphics.FillRectangle(track, bar);
            using (var pen = new Pen(Color.FromArgb(255, 69, 80, 105))) graphics.DrawRectangle(pen, bar);
            int fillWidth = Math.Max(0, (int)((bar.Width - 4) * ratio));
            if (fillWidth > 0)
            {
                using (var fill = new SolidBrush(Color.FromArgb(255, 239, 83))) graphics.FillRectangle(fill, bar.X + 2, bar.Y + 2, fillWidth, bar.Height - 3);
            }
            using (var font = new Font("Consolas", 6f, FontStyle.Bold))
            using (var brush = new SolidBrush(Color.FromArgb(210, 222, 235)))
                graphics.DrawString(progressLabel, font, brush, 104, 65);
        }

        private static void DrawPixelButton(Graphics graphics, Rectangle bounds, string glyph)
        {
            PetActionButton.Draw(graphics, bounds, glyph, false, false, true, false);
        }

        private void AddActionButton(Rectangle bounds, string glyph, string label, Action action)
        {
            var button = new PetActionButton(glyph) { Bounds = bounds, AccessibleName = label, AccessibleDescription = label, TabIndex = Controls.Count };
            button.Click += delegate { action(); };
            actionToolTip.SetToolTip(button, label);
            Controls.Add(button);
        }

        private void LoadCardThemes()
        {
            string[] names = { "egg-center-v2.png", "gen1-version-v2.png", "gen2-version-v2.png", "gen3-oras-v3.png", "gen4-version-v2.png" };
            for (int i = 0; i < names.Length; i++)
            {
                string path = Path.Combine(basePath, "assets", "generation-themes", names[i]);
                if (!File.Exists(path)) continue;
                try
                {
                    using (var source = Image.FromFile(path)) cardThemes[i] = new Bitmap(source);
                }
                catch (IOException) { }
                catch (ArgumentException) { }
            }
        }

        private static void DrawPokedexButton(Graphics graphics, Rectangle bounds)
        {
            PetActionButton.Draw(graphics, bounds, "ball", false, false, true, false);
        }

        private void OnTyped()
        {
            if (InvokeRequired) { BeginInvoke(new Action(OnTyped)); return; }
            state.Total++;
            EvolutionPath path = catalog.GetPath(state.ActivePath);
            if (state.CanGain != 0 && (state.Stage == 0 || state.Stage < path.Keys.Length))
            {
                state.Xp++;
                if (state.Xp >= required[state.Stage])
                {
                    bool hatched = state.Stage == 0;
                    state.Stage = hatched ? path.IndexOf(state.HatchKey) + 1 : state.Stage + 1;
                    state.ActiveKey = path.Keys[state.Stage - 1];
                    if (hatched) state.ActiveShiny = state.HatchShiny;
                    state.Xp = 0;
                    state.DiscoveredKeys.Add(state.ActiveKey);
                    if (state.ActiveShiny) state.ShinyKeys.Add(state.ActiveKey);
                    ScheduleAutoReroll(DateTime.UtcNow);
                    UpdateSprite();
                    if (pokedex != null && !pokedex.IsDisposed) pokedex.RefreshDiscoveries();
                    tray.ShowBalloonTip(2200, "Pokechi", (state.ActiveShiny ? "이로치 " : "") + catalog.Get(state.ActiveKey).Name + (hatched ? "가 부화했어요!" : "로 진화했어요!"), ToolTipIcon.Info);
                }
                RememberProgress();
            }
            dirty = true;
            Invalidate();
        }

        private void UpdateSprite()
        {
            int size = state.Stage == 0 ? 32 : 50;
            sprite.Size = new Size(size, size);
            sprite.Location = new Point((ClientSize.Width - size) / 2, state.Stage == 0 ? 87 : 84);
            isIdle = false;
            nextIdleAt = DateTime.UtcNow.AddMilliseconds(motionRandom.Next(3500, 7500));
            ChangeAnimation(state.Stage > 0);
            sprite.FlipHorizontal = false;
            walkDirection = 1;
            shinySparkles = state.Stage > 0 && state.ActiveShiny ? new ShinySparkles(motionRandom, DateTime.UtcNow) : null;
            Invalidate();
        }

        private void ChangeAnimation(bool walking)
        {
            string path = state.Stage == 0
                ? Path.Combine(basePath, "assets", "pokeball.gif")
                : catalog.Sprite(state.ActiveKey, walking, state.ActiveShiny);
            if (sprite.Image != null) sprite.Image.Dispose();
            if (File.Exists(path)) sprite.Image = Image.FromFile(path);
            sprite.Invalidate();
        }

        private void WalkStep()
        {
            if (state.Stage == 0 || dragging || !Visible || WindowState == FormWindowState.Minimized) return;
            DateTime now = DateTime.UtcNow;
            if (shinySparkles != null)
            {
                if (shinySparkles.IsActive(now)) { Invalidate(); return; }
                shinySparkles = null;
                Invalidate();
            }
            if (isIdle)
            {
                if (now >= walkAgainAt)
                {
                    isIdle = false;
                    ChangeAnimation(true);
                    nextIdleAt = now.AddMilliseconds(motionRandom.Next(4000, 8500));
                }
                return;
            }
            if (now >= nextIdleAt)
            {
                isIdle = true;
                walkAgainAt = now.AddMilliseconds(motionRandom.Next(1200, 2500));
                sprite.FlipHorizontal = false;
                ChangeAnimation(false);
                Invalidate();
                return;
            }
            int minX = 14;
            int maxX = ClientSize.Width - sprite.Width - 14;
            int next = sprite.Left + walkDirection;
            if (next <= minX) { next = minX; walkDirection = 1; }
            else if (next >= maxX) { next = maxX; walkDirection = -1; }
            sprite.Left = next;
            sprite.FlipHorizontal = walkDirection < 0;
            sprite.Invalidate();
            Invalidate();
        }

        private void ResetPokemon()
        {
            PokemonSpecies next = catalog.Draw(state.DiscoveredKeys);
            if (next == null)
            {
                MessageBox.Show("도감의 포켓몬을 모두 발견했습니다!", "Pokechi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            choosingNewPokemon = true;
            DialogResult choice;
            try { choice = MessageBox.Show(this, "현재 포켓몬은 보관하고 새로운 몬스터볼을 받을까요?\n이미 발견한 포켓몬은 다시 나오지 않습니다.", "Pokechi", MessageBoxButtons.YesNo, MessageBoxIcon.Question); }
            finally { choosingNewPokemon = false; }
            if (choice != DialogResult.Yes) return;
            RememberProgress();
            if (!TrySaveState()) return;
            StartNextPokemon(next);
        }

        private void StartNextPokemon(PokemonSpecies next)
        {
            CancelAutoReroll();
            state.Stage = 0;
            state.Xp = 0;
            state.ActiveKey = "";
            state.ActiveShiny = false;
            state.HatchKey = next.Key;
            state.HatchShiny = catalog.RollShiny();
            state.ActivePath = catalog.PickPath(next.Key, null).Id;
            state.CanGain = 1;
            dirty = true;
            UpdateSprite();
            SaveState();
        }

        private bool IsGrowthComplete()
        {
            var path = catalog.GetPath(state.ActivePath);
            return state.Stage > 0 && state.CanGain != 0 && path != null && state.Stage >= path.Keys.Length;
        }

        private void ScheduleAutoReroll(DateTime now)
        {
            state.AutoRerollPending = state.AutoReroll && IsGrowthComplete();
            autoRerollAt = state.AutoRerollPending ? (DateTime?)now.AddSeconds(AutoRerollDelaySeconds) : null;
            dirty = true;
        }

        private void CancelAutoReroll()
        {
            state.AutoRerollPending = false;
            autoRerollAt = null;
            dirty = true;
        }

        private void ToggleAutoReroll()
        {
            state.AutoReroll = !state.AutoReroll;
            if (state.AutoReroll) ScheduleAutoReroll(DateTime.UtcNow); else CancelAutoReroll();
            UpdateAutoRerollButton();
            SaveState();
        }

        private void UpdateAutoRerollButton()
        {
            autoRerollButton.Glyph = state.AutoReroll ? "자동 ON" : "자동 OFF";
            autoRerollButton.AccessibleName = "자동 리롤 " + (state.AutoReroll ? "켜짐" : "꺼짐");
            autoRerollButton.AccessibleDescription = "성장 완료 후 5초 뒤 새 알 받기. 도감에서 다시 꺼낸 포켓몬은 유지합니다.";
            actionToolTip.SetToolTip(autoRerollButton, autoRerollButton.AccessibleName + " · 성장 완료 후 5초 뒤 새 알");
        }

        internal void ProcessAutoReroll(DateTime now)
        {
            if (!state.AutoReroll || !state.AutoRerollPending || !autoRerollAt.HasValue || now < autoRerollAt.Value) return;
            if (choosingNewPokemon || (pokedex != null && !pokedex.IsDisposed && pokedex.Visible)) return;
            if (!IsGrowthComplete()) { CancelAutoReroll(); return; }
            // Save discovery, shiny and path progress before choosing the next egg.
            RememberProgress();
            if (!TrySaveState()) return;
            var next = catalog.Draw(state.DiscoveredKeys);
            if (next == null) { CancelAutoReroll(); SaveState(); return; }
            StartNextPokemon(next);
        }

        private void ToggleVisible() { if (!Visible || WindowState == FormWindowState.Minimized) RestoreWindow(); else Hide(); }
        private void RestoreWindow()
        {
            bool wasHidden = !Visible || WindowState == FormWindowState.Minimized;
            if (!Visible) Show();
            WindowState = FormWindowState.Normal;
            ShowInTaskbar = true;
            Activate();
            BringToFront();
            if (wasHidden && state.Stage > 0 && state.ActiveShiny &&
                (shinySparkles == null || !shinySparkles.IsActive(DateTime.UtcNow)))
            {
                shinySparkles = new ShinySparkles(motionRandom, DateTime.UtcNow);
                Invalidate();
            }
        }
        private void HideToTray()
        {
            WindowState = FormWindowState.Minimized;
            tray.ShowBalloonTip(1800, "Pokechi", "최소화했습니다. 작업 표시줄이나 트레이 아이콘을 클릭하면 다시 열립니다.", ToolTipIcon.Info);
        }

        private void ShowPokedex()
        {
            if (pokedex == null || pokedex.IsDisposed)
                pokedex = new PokedexWindow(catalog, state, SelectPokemonFromPokedex);
            pokedex.RefreshDiscoveries();
            if (!pokedex.Visible) pokedex.Show();
            if (pokedex.WindowState == FormWindowState.Minimized) pokedex.WindowState = FormWindowState.Normal;
            pokedex.Activate();
        }

        private void RememberProgress()
        {
            if (state.CanGain == 0 || state.Stage == 0) return;
            state.Progress[state.ActivePath] = new PokemonProgress { Key = state.ActiveKey, Xp = state.Xp, IsShiny = state.ActiveShiny };
        }

        private void SelectPokemonFromPokedex(string key, bool shiny)
        {
            if (!state.DiscoveredKeys.Contains(key)) return;
            CancelAutoReroll();
            RememberProgress();
            EvolutionPath path = null;
            PokemonProgress progress = null;
            foreach (EvolutionPath candidate in catalog.Paths)
            {
                PokemonProgress raised;
                if (candidate.IndexOf(key) >= 0 && state.Progress.TryGetValue(candidate.Id, out raised) && raised.Key == key)
                { path = candidate; progress = raised; break; }
            }
            if (path == null)
            {
                path = catalog.PickPath(key, state.ActivePath);
                state.Progress.TryGetValue(path.Id, out progress);
            }
            state.ActivePath = path.Id;
            state.ActiveKey = key;
            state.ActiveShiny = shiny && state.ShinyKeys.Contains(key);
            state.Stage = path.IndexOf(key) + 1;
            if (progress == null || progress.Key == key)
            {
                state.Xp = progress == null ? 0 : progress.Xp;
                state.CanGain = 1;
            }
            else
            {
                state.Xp = 0;
                state.CanGain = 0;
            }
            dirty = true;
            UpdateSprite();
            SaveState();
            RestoreWindow();
            if (pokedex != null && !pokedex.IsDisposed) pokedex.Hide();
        }

        private void BeginDrag(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { dragging = true; dragStart = e.Location; } }
        private void MoveDrag(object sender, MouseEventArgs e) { if (dragging) Location = new Point(Left + e.X - dragStart.X, Top + e.Y - dragStart.Y); }
        private void EndDrag(object sender, MouseEventArgs e) { dragging = false; state.Left = Left; state.Top = Top; dirty = true; }

        private void SaveState()
        {
            TrySaveState();
        }

        private bool TrySaveState()
        {
            state.Left = Left; state.Top = Top;
            try { state.Save(statePath); dirty = false; return true; } catch { return false; }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            saveTimer.Stop();
            walkTimer.Stop();
            actionToolTip.Dispose();
            SaveState();
            if (keyboard != null) keyboard.Dispose();
            if (pokedex != null && !pokedex.IsDisposed) pokedex.Close();
            foreach (Image theme in cardThemes) if (theme != null) theme.Dispose();
            tray.Visible = false;
            base.OnFormClosing(e);
        }

        private Point DefaultLocation()
        {
            var area = Screen.PrimaryScreen.WorkingArea;
            return new Point(area.Right - Width - 24, area.Bottom - Height - 24);
        }
        private bool ValidLocation(int x, int y) { return x >= SystemInformation.VirtualScreen.Left && y >= SystemInformation.VirtualScreen.Top && x < SystemInformation.VirtualScreen.Right && y < SystemInformation.VirtualScreen.Bottom; }
        private static string StartupValue { get { return "PokechiDesktop"; } }
        private static RegistryKey StartupKey() { return Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", true); }
        private bool IsStartupEnabled() { using (var key = StartupKey()) return key != null && key.GetValue(StartupValue) != null; }
        private void SetStartup(bool enabled)
        {
            try { using (var key = StartupKey()) { if (enabled) key.SetValue(StartupValue, "\"" + Application.ExecutablePath + "\""); else key.DeleteValue(StartupValue, false); } }
            catch (Exception ex) { MessageBox.Show("시작 프로그램 설정을 바꾸지 못했습니다.\n" + ex.Message, "Pokechi", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }

    internal sealed class PokedexWindow : Form
    {
        private readonly PokemonCatalog catalog;
        private readonly PetState state;
        private readonly Action<string, bool> selectPokemon;
        private readonly List<PokedexCard> cards = new List<PokedexCard>();
        private readonly List<PokedexRegionButton> regionButtons = new List<PokedexRegionButton>();
        private readonly FlowLayoutPanel grid = new FlowLayoutPanel();
        private readonly CheckBox discoveredOnly = new CheckBox();
        private readonly Image[] themes = new Image[5];
        private readonly Rectangle minimizeBounds = new Rectangle(716, 22, 27, 27);
        private readonly Rectangle closeBounds = new Rectangle(749, 22, 27, 27);
        private int selectedGeneration;
        private bool dragging;
        private Point dragStart;

        public PokedexWindow(PokemonCatalog catalog, PetState state, Action<string, bool> selectPokemon)
        {
            this.catalog = catalog;
            this.state = state;
            this.selectPokemon = selectPokemon;
            Text = "포켓치 도감";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(790, 520);
            BackColor = Color.FromArgb(13, 21, 32);
            ForeColor = Color.White;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            DoubleBuffered = true;

            LoadThemes();
            string[] labels = { "전체 도감", "1세대 · 관동", "2세대 · 성도", "3세대 · 호연", "4세대 · 신오" };
            for (int i = 0; i < labels.Length; i++)
            {
                int generation = i;
                var button = new PokedexRegionButton(i, labels[i])
                { Location = new Point(19, 186 + i * 38), Size = new Size(151, 32), Selected = i == 0 };
                button.Click += delegate { SelectGeneration(generation); };
                regionButtons.Add(button);
                Controls.Add(button);
            }

            discoveredOnly.Name = "DiscoveredOnly";
            discoveredOnly.Text = "발견한 포켓몬만 보기";
            discoveredOnly.Location = new Point(19, 390);
            discoveredOnly.Size = new Size(160, 30);
            discoveredOnly.Font = new Font("Malgun Gothic", 8.5f, FontStyle.Bold);
            discoveredOnly.ForeColor = Color.FromArgb(248, 237, 225);
            discoveredOnly.BackColor = Color.FromArgb(109, 41, 53);
            discoveredOnly.FlatStyle = FlatStyle.Flat;
            discoveredOnly.CheckedChanged += delegate { ApplyFilters(); };
            Controls.Add(discoveredOnly);

            grid.Location = new Point(190, 145);
            grid.Size = new Size(ClientSize.Width - 190, ClientSize.Height - 145);
            grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            grid.AutoScroll = true;
            grid.WrapContents = true;
            grid.FlowDirection = FlowDirection.LeftToRight;
            grid.Padding = new Padding(10, 8, 8, 14);
            grid.BackColor = Color.FromArgb(13, 21, 32);
            Controls.Add(grid);
            grid.SuspendLayout();
            LoadPokemonCards();
            grid.ResumeLayout(true);
            MouseDown += BeginDexDrag;
            MouseMove += MoveDexDrag;
            MouseUp += EndDexDrag;
            RefreshDiscoveries();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            using (var red = new SolidBrush(Color.FromArgb(122, 44, 54))) g.FillRectangle(red, 0, 0, ClientSize.Width, 82);
            using (var highlight = new SolidBrush(Color.FromArgb(169, 67, 71))) g.FillRectangle(highlight, 0, 0, ClientSize.Width, 5);
            using (var lower = new SolidBrush(Color.FromArgb(75, 31, 42))) g.FillRectangle(lower, 0, 70, ClientSize.Width, 12);
            using (var sidebar = new SolidBrush(Color.FromArgb(109, 41, 53))) g.FillRectangle(sidebar, 0, 82, 190, ClientSize.Height - 82);
            using (var edge = new SolidBrush(Color.FromArgb(141, 53, 64))) g.FillRectangle(edge, 7, 82, 5, ClientSize.Height - 82);
            using (var hinge = new SolidBrush(Color.FromArgb(52, 28, 41))) g.FillRectangle(hinge, 185, 82, 5, ClientSize.Height - 82);
            using (var frame = new Pen(Color.FromArgb(212, 107, 104), 2)) g.DrawRectangle(frame, 1, 1, ClientSize.Width - 3, ClientSize.Height - 3);
            using (var separator = new Pen(Color.FromArgb(204, 123, 112), 3)) g.DrawLine(separator, 1, 81, ClientSize.Width - 2, 81);
            DrawDexLens(g);
            DrawDexSidebar(g);
            int found = 0;
            foreach (var card in cards) if (card.IsDiscovered) found++;
            using (var title = new Font("Malgun Gothic", 15, FontStyle.Bold))
            using (var subtitle = new Font("Malgun Gothic", 11, FontStyle.Bold))
            using (var sub = new Font("Consolas", 8, FontStyle.Bold))
            using (var white = new SolidBrush(Color.White))
            using (var muted = new SolidBrush(Color.FromArgb(170, 193, 208)))
            using (var gold = new SolidBrush(Color.FromArgb(255, 227, 94)))
            {
                g.DrawString("POKECHI / POKÉDEX", sub, muted, 135, 15);
                g.DrawString("포켓치 도감", title, white, 133, 32);
                g.DrawString("POKÉMON RECORDS", sub, muted, 211, 94);
                g.DrawString("포켓몬 목록", subtitle, white, 210, 111);
                g.DrawString("발견 " + found.ToString("000") + " / " + cards.Count.ToString("000"), sub, gold, 593, 115);
            }
            using (var line = new Pen(Color.FromArgb(119, 144, 166), 2)) g.DrawLine(line, 210, 140, ClientSize.Width - 20, 140);
            using (var accent = new SolidBrush(Color.FromArgb(255, 227, 94))) g.FillRectangle(accent, 210, 139, 84, 3);
            DrawDexButton(g, minimizeBounds, "−", false);
            DrawDexButton(g, closeBounds, "×", true);
        }

        private void LoadPokemonCards()
        {
            foreach (PokemonSpecies species in catalog.Species)
            {
                var card = new PokedexCard(species.Key, species.Number, species.Name,
                    species.Generation, species.Types, themes[species.Generation], catalog.Sprite(species.Key, false),
                    catalog.Sprite(species.Key, false, true), selectPokemon)
                { Size = new Size(260, 109), Margin = new Padding(4, 4, 4, 8) };
                cards.Add(card);
                grid.Controls.Add(card);
            }
        }

        private void LoadThemes()
        {
            string[] names = { null, "gen1-version-v2.png", "gen2-version-v2.png", "gen3-oras-v3.png", "gen4-version-v2.png" };
            for (int i = 1; i < names.Length; i++)
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "generation-themes", names[i]);
                if (!File.Exists(path)) continue;
                try { using (var source = Image.FromFile(path)) themes[i] = new Bitmap(source); }
                catch (IOException) { }
                catch (ArgumentException) { }
            }
        }

        private static void DrawDexLens(Graphics g)
        {
            var smoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var rim = new SolidBrush(Color.FromArgb(233, 222, 211))) g.FillEllipse(rim, 18, 13, 52, 52);
            using (var blue = new SolidBrush(Color.FromArgb(37, 126, 158))) g.FillEllipse(blue, 23, 18, 42, 42);
            using (var shine = new SolidBrush(Color.FromArgb(166, 240, 248))) g.FillEllipse(shine, 30, 22, 16, 16);
            Color[] lights = { Color.FromArgb(228, 95, 91), Color.FromArgb(234, 196, 108), Color.FromArgb(123, 184, 132) };
            for (int i = 0; i < lights.Length; i++)
            {
                using (var border = new SolidBrush(Color.FromArgb(59, 25, 35))) g.FillEllipse(border, 75 + i * 16, 17, 12, 12);
                using (var fill = new SolidBrush(lights[i])) g.FillEllipse(fill, 77 + i * 16, 19, 8, 8);
            }
            g.SmoothingMode = smoothing;
            using (var vent = new SolidBrush(Color.FromArgb(63, 29, 40)))
                for (int i = 0; i < 4; i++) g.FillRectangle(vent, 637 + i * 13, 27, 6, 19);
        }

        private static void DrawDexSidebar(Graphics g)
        {
            using (var display = new SolidBrush(Color.FromArgb(18, 43, 50))) g.FillRectangle(display, 18, 103, 153, 66);
            using (var border = new Pen(Color.FromArgb(212, 151, 131), 2)) g.DrawRectangle(border, 18, 103, 153, 66);
            using (var inner = new Pen(Color.FromArgb(40, 73, 84), 2)) g.DrawRectangle(inner, 22, 107, 145, 58);
            using (var small = new Font("Consolas", 8, FontStyle.Bold))
            using (var name = new Font("Malgun Gothic", 9, FontStyle.Bold))
            using (var mint = new SolidBrush(Color.FromArgb(139, 211, 204)))
            using (var cream = new SolidBrush(Color.FromArgb(231, 242, 215)))
            {
                g.DrawString("REGION SELECT", small, mint, 29, 112);
                g.DrawString("세대 선택", name, cream, 28, 133);
            }
            using (var scan = new SolidBrush(Color.FromArgb(78, 142, 131))) g.FillRectangle(scan, 29, 156, 82, 3);
            using (var scan = new SolidBrush(Color.FromArgb(146, 197, 165))) g.FillRectangle(scan, 111, 156, 17, 3);
            using (var line = new Pen(Color.FromArgb(178, 105, 105), 2)) g.DrawLine(line, 19, 384, 169, 384);
            using (var pad = new SolidBrush(Color.FromArgb(38, 30, 42)))
            {
                g.FillRectangle(pad, 29, 453, 14, 44);
                g.FillRectangle(pad, 14, 468, 44, 14);
            }
            using (var hint = new Font("Malgun Gothic", 7.5f))
            using (var brush = new SolidBrush(Color.FromArgb(234, 210, 201)))
                g.DrawString("등록한 포켓몬을 누르면\n다시 불러올 수 있어요", hint, brush, 69, 459);
        }

        private void SelectGeneration(int generation)
        {
            selectedGeneration = generation;
            foreach (var button in regionButtons) button.Selected = button.GenerationIndex == generation;
            ApplyFilters();
        }

        private static void DrawDexButton(Graphics graphics, Rectangle bounds, string text, bool danger)
        {
            using (var fill = new SolidBrush(Color.FromArgb(79, 38, 49))) graphics.FillRectangle(fill, bounds);
            using (var pen = new Pen(Color.FromArgb(216, 138, 123))) graphics.DrawRectangle(pen, bounds);
            using (var font = new Font("Malgun Gothic", 10, FontStyle.Bold))
            using (var brush = new SolidBrush(Color.White))
            {
                var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                graphics.DrawString(text, font, brush, bounds, format);
            }
        }

        public void RefreshDiscoveries()
        {
            foreach (var card in cards) card.SetDiscovered(state.DiscoveredKeys.Contains(card.Key), state.ShinyKeys.Contains(card.Key),
                state.ActiveKey == card.Key && state.ActiveShiny);
            ApplyFilters();
            Invalidate();
        }

        private void ApplyFilters()
        {
            grid.SuspendLayout();
            foreach (var card in cards)
            {
                PokemonSpecies species = catalog.Get(card.Key);
                card.Visible = (selectedGeneration == 0 || species.Generation == selectedGeneration) && (!discoveredOnly.Checked || card.IsDiscovered);
            }
            grid.ResumeLayout(true);
            grid.AutoScrollPosition = Point.Empty;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            if (closeBounds.Contains(e.Location)) Close();
            else if (minimizeBounds.Contains(e.Location)) WindowState = FormWindowState.Minimized;
        }

        private void BeginDexDrag(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left && e.Y < 82) { dragging = true; dragStart = e.Location; } }
        private void MoveDexDrag(object sender, MouseEventArgs e) { if (dragging) Location = new Point(Left + e.X - dragStart.X, Top + e.Y - dragStart.Y); }
        private void EndDexDrag(object sender, MouseEventArgs e) { dragging = false; }

        protected override void Dispose(bool disposing)
        {
            if (disposing) foreach (Image theme in themes) if (theme != null) theme.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class PokedexRegionButton : Button
    {
        public readonly int GenerationIndex;
        private readonly string label;
        private bool selected;

        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }

        public PokedexRegionButton(int generationIndex, string label)
        {
            GenerationIndex = generationIndex;
            this.label = label;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleName = label;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var background = new SolidBrush(selected ? Color.FromArgb(23, 49, 58) : Color.FromArgb(52, 43, 54))) g.FillRectangle(background, ClientRectangle);
            using (var border = new Pen(selected ? Color.FromArgb(240, 217, 147) : Color.FromArgb(198, 128, 117), 2)) g.DrawRectangle(border, 1, 1, Width - 3, Height - 3);
            if (selected) using (var gold = new SolidBrush(Color.FromArgb(255, 227, 94))) g.FillRectangle(gold, 3, 3, 4, Height - 6);
            using (var font = new Font("Malgun Gothic", 8.5f, FontStyle.Bold))
            using (var brush = new SolidBrush(Color.FromArgb(240, 232, 223))) g.DrawString(label, font, brush, 12, 7);
            if (Focused) ControlPaint.DrawFocusRectangle(g, new Rectangle(7, 5, Width - 14, Height - 10));
        }
    }

    internal static class PokemonTypeDisplay
    {
        private sealed class Badge
        {
            public readonly string Name;
            public readonly Color Fill;
            public readonly Color Text;
            public Badge(string name, Color fill, bool darkText)
            {
                Name = name;
                Fill = fill;
                Text = darkText ? Color.FromArgb(18, 28, 39) : Color.White;
            }
        }

        private static readonly Dictionary<string, Badge> badges = new Dictionary<string, Badge>(StringComparer.Ordinal)
        {
            { "normal", new Badge("노말", Color.FromArgb(161, 169, 176), true) },
            { "fighting", new Badge("격투", Color.FromArgb(191, 63, 101), false) },
            { "flying", new Badge("비행", Color.FromArgb(142, 174, 221), true) },
            { "poison", new Badge("독", Color.FromArgb(155, 93, 184), false) },
            { "ground", new Badge("땅", Color.FromArgb(214, 117, 71), true) },
            { "rock", new Badge("바위", Color.FromArgb(184, 171, 125), true) },
            { "bug", new Badge("벌레", Color.FromArgb(132, 171, 42), true) },
            { "ghost", new Badge("고스트", Color.FromArgb(82, 104, 165), false) },
            { "steel", new Badge("강철", Color.FromArgb(102, 151, 169), true) },
            { "fire", new Badge("불꽃", Color.FromArgb(230, 129, 71), true) },
            { "water", new Badge("물", Color.FromArgb(74, 135, 196), false) },
            { "grass", new Badge("풀", Color.FromArgb(88, 164, 85), true) },
            { "electric", new Badge("전기", Color.FromArgb(234, 198, 61), true) },
            { "psychic", new Badge("에스퍼", Color.FromArgb(215, 105, 117), false) },
            { "ice", new Badge("얼음", Color.FromArgb(115, 191, 183), true) },
            { "dragon", new Badge("드래곤", Color.FromArgb(51, 95, 174), false) },
            { "dark", new Badge("악", Color.FromArgb(91, 84, 101), false) },
            { "fairy", new Badge("페어리", Color.FromArgb(217, 141, 197), true) }
        };

        public static string Name(string type) { return badges[type].Name; }

        private static readonly Dictionary<string, Image> icons = new Dictionary<string, Image>(StringComparer.Ordinal);

        private static Image GetIcon(string type)
        {
            Image icon;
            if (icons.TryGetValue(type, out icon)) return icon;
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "type-icons", type + ".png");
            if (File.Exists(path))
            {
                try { using (var source = Image.FromFile(path)) icon = new Bitmap(source); }
                catch (IOException) { }
                catch (ArgumentException) { }
            }
            icons[type] = icon;
            return icon;
        }

        public static void DrawBadge(Graphics graphics, string type, int x, int y)
        {
            Badge badge = badges[type];
            Image icon = GetIcon(type);
            if (icon == null)
            {
                var fallback = new Rectangle(x, y + 2, 56, 17);
                using (var fill = new SolidBrush(badge.Fill)) graphics.FillRectangle(fill, fallback);
                using (var font = new Font("Malgun Gothic", 7f, FontStyle.Bold))
                using (var brush = new SolidBrush(badge.Text))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    graphics.DrawString(badge.Name, font, brush, fallback, format);
                return;
            }

            var smoothing = graphics.SmoothingMode;
            var interpolation = graphics.InterpolationMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            Color light = ControlPaint.Light(badge.Fill, 0.5f);
            Color dark = ControlPaint.Dark(badge.Fill, 0.45f);
            using (var shadow = new SolidBrush(Color.FromArgb(88, 0, 0, 0))) graphics.FillEllipse(shadow, x + 2, y + 2, 24, 24);
            using (var stone = new LinearGradientBrush(new Rectangle(x, y, 26, 26), light, dark, 48f))
                graphics.FillEllipse(stone, x, y, 26, 26);
            using (var lens = new GraphicsPath())
            {
                lens.AddEllipse(x + 2, y + 2, 22, 22);
                var clip = graphics.Save();
                graphics.SetClip(lens);
                using (var ribbon = new Pen(Color.FromArgb(180, light), 5f))
                    graphics.DrawBezier(ribbon, x + 1, y + 20, x + 3, y + 7, x + 11, y + 1, x + 25, y + 7);
                using (var innerColor = new Pen(Color.FromArgb(145, 217, 242, 255), 3f))
                    graphics.DrawBezier(innerColor, x + 4, y + 26, x + 9, y + 17, x + 18, y + 14, x + 22, y + 2);
                using (var lowerRibbon = new Pen(Color.FromArgb(100, dark), 4f))
                    graphics.DrawBezier(lowerRibbon, x + 2, y + 17, x + 11, y + 12, x + 17, y + 20, x + 25, y + 18);
                using (var depth = new LinearGradientBrush(new Rectangle(x, y, 26, 26), Color.FromArgb(6, 255, 255, 255), Color.FromArgb(85, 5, 12, 23), 90f))
                    graphics.FillEllipse(depth, x + 2, y + 2, 22, 22);
                graphics.Restore(clip);
            }
            using (var rim = new Pen(Color.FromArgb(145, 228, 239, 246), 1f)) graphics.DrawEllipse(rim, x + 1, y + 1, 23, 23);
            graphics.DrawImage(icon, new Rectangle(x + 6, y + 6, 14, 14));
            using (var glint = new LinearGradientBrush(new Rectangle(x + 4, y + 3, 13, 7), Color.FromArgb(130, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                graphics.FillEllipse(glint, x + 4, y + 3, 13, 7);
            using (var reflection = new Pen(Color.FromArgb(72, 245, 252, 255), 1f)) graphics.DrawArc(reflection, x + 5, y + 6, 17, 17, 35, 55);
            graphics.SmoothingMode = smoothing;
            graphics.InterpolationMode = interpolation;
            using (var font = new Font("Malgun Gothic", 7f, FontStyle.Bold))
            using (var brush = new SolidBrush(Color.FromArgb(237, 244, 247)))
                graphics.DrawString(badge.Name, font, brush, x + 30, y + 5);
        }
    }

    internal sealed class PokedexCard : Control
    {
        private static readonly string[] regionNames = { "", "관동", "성도", "호연", "신오" };
        public readonly string Key;
        private readonly int number;
        private readonly string pokemonName;
        private readonly int generation;
        private readonly string[] types;
        private readonly Image theme;
        private readonly string imagePath;
        private readonly string shinyImagePath;
        private readonly Action<string, bool> selectPokemon;
        private readonly Button shinyToggle = new Button();
        private Image sprite;
        private bool discovered;
        private bool shiny;
        private bool showingShiny;
        private bool initialized;

        public bool IsDiscovered { get { return discovered; } }
        public bool IsShiny { get { return shiny; } }
        public bool IsShowingShiny { get { return showingShiny; } }

        public PokedexCard(string key, int number, string pokemonName, int generation, string[] types, Image theme, string imagePath, string shinyImagePath, Action<string, bool> selectPokemon)
        {
            Key = key;
            this.number = number;
            this.pokemonName = pokemonName;
            this.generation = generation;
            this.types = types;
            this.theme = theme;
            this.imagePath = imagePath;
            this.shinyImagePath = shinyImagePath;
            this.selectPokemon = selectPokemon;
            DoubleBuffered = true;
            AccessibleName = "도감 번호 " + number + " 미발견";
            shinyToggle.Text = "★";
            shinyToggle.AccessibleName = pokemonName + " 이로치 모습 전환";
            shinyToggle.Location = new Point(229, 6);
            shinyToggle.Size = new Size(24, 24);
            shinyToggle.Font = new Font("Malgun Gothic", 10, FontStyle.Bold);
            shinyToggle.FlatStyle = FlatStyle.Flat;
            shinyToggle.FlatAppearance.BorderSize = 1;
            shinyToggle.UseVisualStyleBackColor = false;
            shinyToggle.Cursor = Cursors.Hand;
            shinyToggle.Visible = false;
            shinyToggle.Click += delegate { ToggleShinyPreview(); };
            Controls.Add(shinyToggle);
        }

        public void SetDiscovered(bool value, bool isShiny, bool activeShiny)
        {
            bool wasDiscovered = discovered;
            bool wasShiny = shiny;
            bool previousPreview = showingShiny;
            discovered = value;
            shiny = value && isShiny;
            AccessibleName = discovered ? "도감 번호 " + number + " " + pokemonName + ", " + string.Join(", ", types.Select(PokemonTypeDisplay.Name).ToArray())
                : "도감 번호 " + number + " 미발견";
            if (!initialized || (shiny && !wasShiny)) showingShiny = shiny && activeShiny;
            if (!shiny) showingShiny = false;
            initialized = true;
            Cursor = discovered ? Cursors.Hand : Cursors.Default;
            UpdateShinyButton();
            if (wasDiscovered != discovered || previousPreview != showingShiny || (discovered && sprite == null)) LoadSprite();
            Invalidate();
        }

        private void ToggleShinyPreview()
        {
            if (!shiny) return;
            showingShiny = !showingShiny;
            UpdateShinyButton();
            LoadSprite();
            Invalidate();
        }

        private void UpdateShinyButton()
        {
            shinyToggle.Visible = shiny;
            shinyToggle.BackColor = showingShiny ? Color.FromArgb(255, 213, 69) : Color.FromArgb(39, 48, 69);
            shinyToggle.ForeColor = showingShiny ? Color.FromArgb(19, 25, 36) : Color.FromArgb(255, 213, 69);
            shinyToggle.FlatAppearance.BorderColor = showingShiny ? Color.FromArgb(255, 232, 128) : Color.FromArgb(116, 94, 52);
            shinyToggle.AccessibleDescription = showingShiny ? "현재 이로치 모습" : "현재 일반 모습";
        }

        private void LoadSprite()
        {
            if (sprite != null)
            {
                ImageAnimator.StopAnimate(sprite, null);
                sprite.Dispose();
                sprite = null;
            }
            string path = showingShiny ? shinyImagePath : imagePath;
            if (discovered && File.Exists(path))
            {
                sprite = Image.FromFile(path);
                ImageAnimator.Animate(sprite, delegate { if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(Invalidate)); });
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left && discovered && selectPokemon != null &&
                (!shinyToggle.Visible || !shinyToggle.Bounds.Contains(e.Location)))
                selectPokemon(Key, showingShiny);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.None;
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            if (theme != null)
            {
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(theme, new Rectangle(0, 0, Width, Height));
                e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            }
            else using (var bg = new SolidBrush(Color.FromArgb(18, 35, 54))) e.Graphics.FillRectangle(bg, ClientRectangle);
            using (var shade = new SolidBrush(Color.FromArgb(discovered ? 174 : 215, 7, 15, 25))) e.Graphics.FillRectangle(shade, ClientRectangle);
            using (var pen = new Pen(showingShiny ? Color.FromArgb(255, 219, 93) : discovered ? Color.FromArgb(119, 143, 167) : Color.FromArgb(79, 95, 113), 2)) e.Graphics.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);
            using (var inner = new Pen(Color.FromArgb(37, 56, 75))) e.Graphics.DrawRectangle(inner, 3, 3, Width - 7, Height - 7);
            using (var spriteBack = new SolidBrush(Color.FromArgb(205, 8, 17, 27))) e.Graphics.FillRectangle(spriteBack, 9, 27, 70, 70);
            using (var spriteBorder = new Pen(Color.FromArgb(110, 134, 154))) e.Graphics.DrawRectangle(spriteBorder, 9, 27, 70, 70);
            using (var numFont = new Font("Consolas", 8, FontStyle.Bold))
            using (var muted = new SolidBrush(Color.FromArgb(180, 198, 211))) e.Graphics.DrawString("No." + number.ToString("000") + " · " + regionNames[generation], numFont, muted, 88, 16);
            if (discovered && sprite != null)
            {
                ImageAnimator.UpdateFrames(sprite);
                e.Graphics.DrawImage(sprite, new Rectangle(12, 30, 64, 64), 0, 0, sprite.Width, sprite.Height, GraphicsUnit.Pixel);
            }
            else
            {
                using (var lockFont = new Font("Consolas", 28, FontStyle.Bold))
                using (var lockBrush = new SolidBrush(Color.FromArgb(85, 101, 119))) e.Graphics.DrawString("?", lockFont, lockBrush, 30, 41);
            }
            using (var nameFont = new Font("Malgun Gothic", 10f, FontStyle.Bold))
            using (var nameBrush = new SolidBrush(showingShiny ? Color.FromArgb(255, 219, 93) : discovered ? Color.White : Color.FromArgb(82, 94, 119)))
            using (var nameFormat = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                e.Graphics.DrawString(discovered ? pokemonName : "미발견", nameFont, nameBrush, new RectangleF(88, 39, Width - 102, 25),
                    nameFormat);
            if (discovered)
                for (int i = 0; i < types.Length; i++) PokemonTypeDisplay.DrawBadge(e.Graphics, types[i], 88 + i * 76, 60);
            using (var stageFont = new Font("Malgun Gothic", 7.5f, FontStyle.Bold))
            using (var stageBrush = new SolidBrush(discovered ? Color.FromArgb(255, 213, 69) : Color.FromArgb(66, 76, 98)))
                e.Graphics.DrawString(shiny ? (showingShiny ? "이로치 모습" : "일반 모습") : discovered ? "등록 완료" : "미등록", stageFont, stageBrush, 89, 89);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && sprite != null) { ImageAnimator.StopAnimate(sprite, null); sprite.Dispose(); sprite = null; }
            base.Dispose(disposing);
        }
    }
}
