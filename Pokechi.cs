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
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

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
        public bool UpdateRewardClaimed;
        public readonly HashSet<string> DiscoveredKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> ShinyKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, PokemonProgress> Progress = new Dictionary<string, PokemonProgress>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, PokemonProgress> ColorProgress = new Dictionary<string, PokemonProgress>(StringComparer.OrdinalIgnoreCase);
        private bool legacySave;
        public int Left = -1;
        public int Top = -1;

        public static string ColorProgressId(string path, bool shiny) { return path + "|" + (shiny ? "shiny" : "normal"); }

        public static PetState Load(string path, PokemonCatalog catalog)
        {
            var state = new PetState();
            if (!File.Exists(path))
            {
                string[] starters = catalog.Gen5Only ? new[] { "snivy", "tepig", "oshawott" } : catalog.HasGen7
                    ? new[] { "bulbasaur", "charmander", "squirtle", "chikorita", "cyndaquil", "totodile", "treecko", "torchic", "mudkip", "turtwig", "chimchar", "piplup", "snivy", "tepig", "oshawott", "chespin", "fennekin", "froakie", "rowlet", "litten", "popplio" }
                    : catalog.HasGen6
                    ? new[] { "bulbasaur", "charmander", "squirtle", "chikorita", "cyndaquil", "totodile", "treecko", "torchic", "mudkip", "turtwig", "chimchar", "piplup", "snivy", "tepig", "oshawott", "chespin", "fennekin", "froakie" }
                    : catalog.HasGen5
                    ? new[] { "bulbasaur", "charmander", "squirtle", "chikorita", "cyndaquil", "totodile", "treecko", "torchic", "mudkip", "turtwig", "chimchar", "piplup", "snivy", "tepig", "oshawott" }
                    : new[] { "bulbasaur", "charmander", "squirtle", "chikorita", "cyndaquil", "totodile", "treecko", "torchic", "mudkip", "turtwig", "chimchar", "piplup" };
                if (catalog.HasGen8 && !catalog.Gen5Only) starters = starters.Concat(new[] { "grookey", "scorbunny", "sobble" }).ToArray();
                if (catalog.HasGen9 && !catalog.Gen5Only) starters = starters.Concat(new[] { "sprigatito", "fuecoco", "quaxly" }).ToArray();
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
                        case "colorProgress":
                            var fields = parts[1].Split(';');
                            int progressXp;
                            if ((fields.Length == 3 || fields.Length == 4) && catalog.GetPath(fields[0]) != null && catalog.Get(fields[1]) != null && int.TryParse(fields[2], out progressXp))
                            {
                                var progress = new PokemonProgress { Key = fields[1], Xp = Math.Max(0, progressXp), IsShiny = fields.Length == 4 && fields[3] == "1" };
                                string colorId = ColorProgressId(fields[0], progress.IsShiny);
                                if (parts[0] == "progress")
                                {
                                    state.Progress[fields[0]] = progress;
                                    if (!state.ColorProgress.ContainsKey(colorId)) state.ColorProgress[colorId] = progress;
                                }
                                else state.ColorProgress[colorId] = progress;
                            }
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
                        case "updateRewardClaimed": state.UpdateRewardClaimed = value == 1; break;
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
                        state.ColorProgress[ColorProgressId(raisedPath.Id, false)] = state.Progress[raisedPath.Id];
                    }
                }
                if (state.Stage > 0)
                {
                    state.ActiveKey = oldLines[state.Line][state.Stage - 1];
                    for (int stage = 0; stage < state.Stage; stage++) state.DiscoveredKeys.Add(oldLines[state.Line][stage]);
                    state.ActivePath = catalog.PickPath(state.ActiveKey, null).Id;
                    if (state.CanGain != 0)
                        state.Progress[state.ActivePath] = new PokemonProgress { Key = state.ActiveKey, Xp = Math.Max(0, state.Xp) };
                        state.ColorProgress[ColorProgressId(state.ActivePath, false)] = state.Progress[state.ActivePath];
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
            state.DiscoveredKeys.UnionWith(state.ShinyKeys);
            return state;
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (legacySave && File.Exists(path) && !File.Exists(path + ".legacy.bak")) File.Copy(path, path + ".legacy.bak");
            var temp = path + ".tmp";
            File.WriteAllLines(temp, BackupLines());
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            legacySave = false;
        }

        internal string[] BackupLines()
        {
            var lines = new List<string> {
                "stage=" + Stage, "xp=" + Xp, "total=" + Total,
                "activeKey=" + ActiveKey, "hatchKey=" + HatchKey, "activePath=" + ActivePath,
                "activeShiny=" + (ActiveShiny ? 1 : 0), "hatchShiny=" + (HatchShiny ? 1 : 0),
                "autoReroll=" + (AutoReroll ? 1 : 0), "autoRerollPending=" + (AutoRerollPending ? 1 : 0),
                "updateRewardClaimed=" + (UpdateRewardClaimed ? 1 : 0),
                "canGain=" + CanGain, "discoveredKeys=" + string.Join(",", DiscoveredKeys),
                "shinyKeys=" + string.Join(",", ShinyKeys),
                "left=" + Left, "top=" + Top
            };
            foreach (var item in Progress) lines.Add("progress=" + item.Key + ";" + item.Value.Key + ";" + item.Value.Xp + ";" + (item.Value.IsShiny ? 1 : 0));
            foreach (var item in ColorProgress)
            {
                int separator = item.Key.LastIndexOf('|');
                if (separator > 0)
                    lines.Add("colorProgress=" + item.Key.Substring(0, separator) + ";" + item.Value.Key + ";" + item.Value.Xp + ";" + (item.Value.IsShiny ? 1 : 0));
            }
            return lines.ToArray();
        }
    }

    internal sealed class PokemonProgress
    {
        public string Key;
        public int Xp;
        public bool IsShiny;
    }

    // Legacy gift logic is retained for isolated template previews and save compatibility only.

    internal sealed class UpdateRewardReceipt
    {
        internal string[] Keys = new string[0];
        internal bool Revealed;
    }

    internal static class UpdateRewardManager
    {
        private const string MarkerName = "update-reward-shiny-2026-10.claim";

        // Preserve an earlier device gift for the first linked account. The
        // account store records which account received this migration.
        internal static UpdateRewardReceipt LegacyReceipt(string dataDirectory, PokemonCatalog catalog)
        {
            string marker = Path.Combine(dataDirectory, MarkerName);
            if (!File.Exists(marker)) return null;
            var lines = File.ReadAllLines(marker);
            if (lines.Length != 6 || lines[0] != "2026-10" || (lines[1] != "shown=0" && lines[1] != "shown=1") ||
                !Path.IsPathRooted(lines[2]) || lines[3] == lines[4] || lines[3] == lines[5] || lines[4] == lines[5] ||
                lines.Skip(3).Any(key => catalog.Get(key) == null))
                throw new InvalidDataException("업데이트 보상 수령 기록을 읽을 수 없습니다. 원본은 보존했습니다.");
            return new UpdateRewardReceipt { Keys = lines.Skip(3).ToArray(), Revealed = lines[1] == "shown=1" };
        }

        internal static string[] PickThree(PokemonCatalog catalog, PetState state)
        {
            var random = new Random();
            bool legendUnlocked = catalog.IsLegendFormUnlocked(state.DiscoveredKeys, state.ShinyKeys, true);
            var available = catalog.AvailableSpecies.Where(item => item.Key != "arceus_legend" || legendUnlocked).ToList();
            var allGroups = available.GroupBy(item => item.Number).ToList();
            var groups = available.Where(item => !state.ShinyKeys.Contains(item.Key))
                .GroupBy(item => item.Number).ToList();
            var keys = new List<string>();
            var usedNumbers = new HashSet<int>();
            while (keys.Count < 3)
            {
                // A completed shiny dex cannot gain three new entries. Still
                // settle the one-time claim with three distinct display cards.
                if (groups.Count == 0) groups = allGroups.Where(group => !usedNumbers.Contains(group.Key)).ToList();
                if (groups.Count == 0) break;
                int best = groups.Min(group => group.Min(item => (item.IsRare ? 10 : 0) + item.Tier));
                var eligible = groups.Where(group => group.Min(item => (item.IsRare ? 10 : 0) + item.Tier) == best).ToList();
                var chosen = eligible[random.Next(eligible.Count)];
                var forms = chosen.ToList();
                keys.Add(forms[random.Next(forms.Count)].Key);
                usedNumbers.Add(chosen.Key);
                groups.Remove(chosen);
            }
            return keys.ToArray();
        }

        internal static bool Apply(PetState state, IEnumerable<string> keys, PokemonCatalog catalog)
        {
            bool changed = false;
            foreach (string key in keys)
            {
                if (catalog.Get(key) == null) throw new InvalidDataException("보상 포켓몬을 도감에서 찾지 못했습니다.");
                changed |= state.ShinyKeys.Add(key);
                changed |= state.DiscoveredKeys.Add(key);
            }
            return changed;
        }

        internal static bool ApplyReceipt(PetState state, UpdateRewardReceipt receipt, string statePath, PokemonCatalog catalog)
        {
            bool changed = Apply(state, receipt.Keys, catalog);
            if (changed || !state.UpdateRewardClaimed)
            {
                bool previouslyClaimed = state.UpdateRewardClaimed;
                state.UpdateRewardClaimed = true;
                try { state.Save(statePath); }
                catch { state.UpdateRewardClaimed = previouslyClaimed; throw; }
            }
            return changed;
        }
    }

    internal sealed class RewardRevealCard : Control
    {
        private static readonly Color Gold = Color.FromArgb(220, 188, 112);
        private static readonly Color Muted = Color.FromArgb(116, 139, 160);
        private readonly int number;
        private Image sprite;
        private string pokemonName;
        private float opening;
        private Rectangle spriteBounds;
        private EventHandler frameChanged;

        internal RewardRevealCard(int number)
        {
            this.number = number;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        internal void SetReward(Image image, string name)
        {
            if (sprite != null && frameChanged != null) ImageAnimator.StopAnimate(sprite, frameChanged);
            sprite = image;
            pokemonName = name;
            spriteBounds = VisiblePixels(image);
            frameChanged = delegate {
                if (IsHandleCreated && !IsDisposed)
                    try { BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) Invalidate(); }); }
                    catch (InvalidOperationException) { }
            };
            ImageAnimator.Animate(sprite, frameChanged);
            opening = 0f;
            Invalidate();
        }

        private static Rectangle VisiblePixels(Image image)
        {
            using (var bitmap = new Bitmap(image))
            {
                int left = bitmap.Width, top = bitmap.Height, right = -1, bottom = -1;
                for (int y = 0; y < bitmap.Height; y++)
                    for (int x = 0; x < bitmap.Width; x++)
                        if (bitmap.GetPixel(x, y).A > 8)
                        {
                            left = Math.Min(left, x); top = Math.Min(top, y);
                            right = Math.Max(right, x); bottom = Math.Max(bottom, y);
                        }
                return right < left ? new Rectangle(0, 0, bitmap.Width, bitmap.Height) :
                    Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
            }
        }

        internal bool Advance()
        {
            opening = Math.Min(1f, opening + 0.09f);
            Invalidate();
            return opening >= 1f;
        }

        internal void Finish() { opening = 1f; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(26, 42, 62));
            bool opened = sprite != null;
            using (var border = new Pen(opened ? Gold : Color.FromArgb(96, 125, 150), 1f))
            using (var line = new Pen(opened ? Color.FromArgb(147, 119, 64) : Color.FromArgb(54, 77, 101)))
            {
                g.DrawRectangle(border, 1, 1, Width - 3, Height - 3);
                g.DrawLine(line, 9, 30, Width - 10, 30);
                g.DrawLine(line, 9, Height - 37, Width - 10, Height - 37);
            }
            using (var font = new Font("Malgun Gothic", 8f, FontStyle.Bold))
                TextRenderer.DrawText(g, "NO. " + number.ToString("00"), font,
                    new Rectangle(13, 7, 80, 21), opened ? Gold : Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using (var light = new SolidBrush(opened ? Color.FromArgb(225, 203, 137) : Color.FromArgb(68, 96, 123)))
                g.FillEllipse(light, Width - 24, 13, 7, 7);

            var stage = new Rectangle(10, 38, Width - 20, Height - 84);
            using (var glow = new SolidBrush(Color.FromArgb(opened ? 44 : 22, 58, 147, 174)))
                g.FillEllipse(glow, stage.X + 12, stage.Y + 3, stage.Width - 24, stage.Height - 6);
            if (opened)
            {
                if (sprite != null)
                {
                    ImageAnimator.UpdateFrames(sprite);
                    float scale = Math.Min((float)(stage.Width - 16) / spriteBounds.Width,
                        (float)(stage.Height - 5) / spriteBounds.Height);
                    int w = Math.Max(1, (int)(spriteBounds.Width * scale));
                    int h = Math.Max(1, (int)(spriteBounds.Height * scale));
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(sprite, new Rectangle(stage.X + (stage.Width - w) / 2,
                        stage.Y + (stage.Height - h) / 2, w, h), spriteBounds, GraphicsUnit.Pixel);
                }
                // Two shutters slide away from the original sprite; no new Pokemon art is drawn.
                if (opening < 1f)
                {
                    int shutter = (int)(stage.Height * (1f - opening) / 2f);
                    using (var cover = new SolidBrush(Color.FromArgb(34, 54, 76)))
                    using (var seam = new Pen(Gold))
                    {
                        g.FillRectangle(cover, stage.X, stage.Y, stage.Width, shutter);
                        g.FillRectangle(cover, stage.X, stage.Bottom - shutter, stage.Width, shutter);
                        g.DrawLine(seam, stage.X + 12, stage.Y + shutter, stage.Right - 12, stage.Y + shutter);
                        g.DrawLine(seam, stage.X + 12, stage.Bottom - shutter, stage.Right - 12, stage.Bottom - shutter);
                    }
                }
            }
            else
            {
                int cx = stage.X + stage.Width / 2, cy = stage.Y + stage.Height / 2;
                using (var rim = new Pen(Color.FromArgb(148, 175, 194), 2f))
                using (var seam = new Pen(Color.FromArgb(113, 142, 162), 2f))
                using (var hub = new SolidBrush(Color.FromArgb(26, 42, 62)))
                {
                    g.DrawEllipse(rim, cx - 28, cy - 28, 56, 56);
                    g.DrawLine(seam, cx - 28, cy, cx + 28, cy);
                    g.FillEllipse(hub, cx - 9, cy - 9, 18, 18);
                    g.DrawEllipse(rim, cx - 9, cy - 9, 18, 18);
                }
            }

            var caption = new Rectangle(8, Height - 33, Width - 16, 26);
            using (var font = new Font("Malgun Gothic", 9f, FontStyle.Bold))
                TextRenderer.DrawText(g, opened && opening >= .6f ? "✦ " + pokemonName : "미공개",
                    font, caption, opened ? Color.FromArgb(246, 230, 176) : Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && sprite != null && frameChanged != null)
                ImageAnimator.StopAnimate(sprite, frameChanged);
            base.Dispose(disposing);
        }
    }

    internal sealed class UpdateRewardWindow : Form
    {
        private readonly PokemonCatalog catalog;
        private readonly UpdateRewardReceipt receipt;
        private readonly RewardRevealCard[] cards = new RewardRevealCard[3];
        private readonly List<Image> images = new List<Image>();
        private readonly Button reveal;
        private readonly Label progress;
        private readonly System.Windows.Forms.Timer animation;
        private RewardRevealCard animating;
        private int revealed;
        internal bool AllRevealed { get { return revealed == receipt.Keys.Length; } }

        internal UpdateRewardWindow(PokemonCatalog catalog, UpdateRewardReceipt receipt)
        {
            this.catalog = catalog; this.receipt = receipt;
            Text = "선물 템플릿 미리보기";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            ClientSize = new Size(560, 357); FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(15, 29, 45); ForeColor = Color.FromArgb(239, 245, 246);
            DoubleBuffered = true;
            Controls.Add(new Label { Text = "선물 미리보기", Font = new Font("Malgun Gothic", 15f, FontStyle.Bold),
                ForeColor = Color.FromArgb(240, 222, 169), Bounds = new Rectangle(28, 20, 350, 34) });
            Controls.Add(new Label { Text = "예시 데이터입니다. 실제 도감에는 등록되지 않습니다.",
                Font = new Font("Malgun Gothic", 9f), ForeColor = Color.FromArgb(171, 192, 206),
                Bounds = new Rectangle(29, 59, 500, 25) });
            for (int i = 0; i < 3; i++)
            {
                cards[i] = new RewardRevealCard(i + 1) { Bounds = new Rectangle(28 + i * 174, 100, 156, 176) };
                Controls.Add(cards[i]);
            }
            progress = new Label { Text = "0 / 3 공개", Font = new Font("Malgun Gothic", 9f),
                ForeColor = Color.FromArgb(171, 192, 206), Bounds = new Rectangle(30, 307, 126, 26),
                TextAlign = ContentAlignment.MiddleLeft };
            Controls.Add(progress);
            reveal = new Button { Text = "첫 카드 열기", Bounds = new Rectangle(328, 298, 203, 39),
                BackColor = Color.FromArgb(56, 92, 112), ForeColor = Color.FromArgb(247, 241, 216),
                FlatStyle = FlatStyle.Flat, Font = new Font("Malgun Gothic", 9f, FontStyle.Bold) };
            reveal.FlatAppearance.BorderColor = Color.FromArgb(182, 165, 114);
            reveal.FlatAppearance.BorderSize = 1;
            reveal.Click += delegate { if (AllRevealed) Close(); else RevealNext(); };
            Controls.Add(reveal); AcceptButton = reveal;
            animation = new System.Windows.Forms.Timer { Interval = 18 };
            animation.Tick += delegate {
                if (animating == null || animating.Advance())
                {
                    animation.Stop();
                    animating = null;
                    reveal.Enabled = true;
                    reveal.Focus();
                }
            };
        }

        internal void RevealNext()
        {
            if (AllRevealed) return;
            if (animating != null) { animation.Stop(); animating.Finish(); animating = null; }
            int index = revealed++;
            var species = catalog.Get(receipt.Keys[index]);
            Image picture = Image.FromFile(catalog.Sprite(species.Key, false, true));
            images.Add(picture);
            animating = cards[index];
            animating.SetReward(picture, species.Name);
            progress.Text = revealed + " / 3 공개";
            reveal.Text = AllRevealed ? "도감에서 확인" : "다음 카드 열기";
            reveal.Enabled = false;
            animation.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var line = new Pen(Color.FromArgb(62, 87, 105)))
            using (var gold = new Pen(Color.FromArgb(129, 111, 69)))
            {
                e.Graphics.DrawLine(gold, 28, 88, 532, 88);
                e.Graphics.DrawLine(line, 28, 287, 532, 287);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                animation.Stop();
                animation.Dispose();
            }
            base.Dispose(disposing);
            if (disposing) foreach (var item in images) item.Dispose();
        }
    }

    [Flags]
    internal enum InputRecoveryReason { Startup = 1, Manual = 2, SessionReturn = 4, Resume = 8, CallbackFault = 16, InstallRetry = 32 }

    internal interface IKeyboardHookApi
    {
        IntPtr Install(KeyboardHook.HookProc callback);
        void Remove(IntPtr hook);
        IntPtr Next(int code, IntPtr message, IntPtr data);
        int ReadKey(IntPtr data);
    }

    internal sealed class KeyboardHook : IDisposable
    {
        internal delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
        private readonly IKeyboardHookApi api;
        private readonly Func<long> clock;
        private readonly long recoveryDelay;
        private readonly HookProc callback;
        private readonly object workerLock = new object();
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> diagnostics = new System.Collections.Concurrent.ConcurrentQueue<string>();
        private Thread worker;
        private Control dispatcher;
        private IntPtr hook;
        private long pending, nextAttempt;
        private int disposed, recovery = (int)InputRecoveryReason.Startup, diagnosticCount;
        private readonly bool observeSession;

        public KeyboardHook() : this(new NativeHookApi(),
            () => (long)(Stopwatch.GetTimestamp() * (1000.0 / Stopwatch.Frequency)), 5000, true) { }

        internal KeyboardHook(IKeyboardHookApi api, Func<long> clock, long recoveryDelay, bool observeSession)
        {
            this.api = api; this.clock = clock; this.recoveryDelay = recoveryDelay; this.observeSession = observeSession;
            callback = OnKeyboard;
            if (observeSession)
            {
                SystemEvents.SessionSwitch += SessionChanged;
                SystemEvents.PowerModeChanged += PowerChanged;
            }
            Maintain();
        }

        internal bool IsRegistered { get { return Interlocked.CompareExchange(ref hook, IntPtr.Zero, IntPtr.Zero) != IntPtr.Zero; } }
        internal bool IsWorkerAlive { get { lock (workerLock) return worker != null && worker.IsAlive; } }

        internal void RequestRecovery(InputRecoveryReason reason)
        {
            if (Interlocked.CompareExchange(ref disposed, 0, 0) != 0) return;
            int before;
            do { before = Interlocked.CompareExchange(ref recovery, 0, 0); }
            while (Interlocked.CompareExchange(ref recovery, before | (int)reason, before) != before);
        }

        internal void Maintain()
        {
            if (Interlocked.CompareExchange(ref disposed, 0, 0) != 0) return;
            lock (workerLock)
            {
                if (disposed != 0 || (worker != null && worker.IsAlive) || clock() < Interlocked.Read(ref nextAttempt)) return;
                worker = new Thread(Run) { IsBackground = true, Name = "Pokechi input" };
                worker.SetApartmentState(ApartmentState.STA);
                worker.Start();
            }
        }

        private void Run()
        {
            try
            {
                using (var control = new Control())
                using (var timer = new System.Windows.Forms.Timer { Interval = 200 })
                {
                    control.CreateControl();
                    lock (workerLock) dispatcher = control;
                    if (disposed != 0) return;
                    timer.Tick += delegate { Reconnect(); };
                    Reconnect(); timer.Start();
                    if (disposed == 0) Application.Run();
                }
            }
            catch (Exception error)
            {
                Report("worker-failed", 0, error);
                Interlocked.Exchange(ref nextAttempt, clock() + recoveryDelay);
                RequestRecovery(InputRecoveryReason.InstallRetry);
            }
            finally
            {
                var previous = Interlocked.Exchange(ref hook, IntPtr.Zero);
                if (previous != IntPtr.Zero) try { api.Remove(previous); } catch (Exception error) { Report("cleanup-failed", 0, error); }
                lock (workerLock) dispatcher = null;
            }
        }

        private void Reconnect()
        {
            if (disposed != 0) { Application.ExitThread(); return; }
            if (!IsRegistered) RequestRecovery(InputRecoveryReason.InstallRetry);
            if (clock() < Interlocked.Read(ref nextAttempt)) return;
            int reasons = Interlocked.Exchange(ref recovery, 0);
            if (reasons == 0) return;
            Interlocked.Exchange(ref nextAttempt, clock() + recoveryDelay);
            try
            {
                var previous = Interlocked.CompareExchange(ref hook, IntPtr.Zero, IntPtr.Zero);
                // Do not register a second listener if removal of the first one failed.
                if (previous != IntPtr.Zero) api.Remove(previous);
                Interlocked.Exchange(ref hook, IntPtr.Zero);
                IntPtr installed = api.Install(callback);
                if (installed == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
                Interlocked.Exchange(ref hook, installed);
                Report("registered", reasons, null);
            }
            catch (Exception error)
            {
                Report("reconnect-failed", reasons, error);
                RequestRecovery((InputRecoveryReason)reasons | InputRecoveryReason.InstallRetry);
            }
        }

        internal int TakePending(int maximum)
        {
            if (maximum < 1) throw new ArgumentOutOfRangeException("maximum");
            long before; int count;
            do { before = Interlocked.Read(ref pending); count = (int)Math.Min(before, maximum); }
            while (Interlocked.CompareExchange(ref pending, before - count, before) != before);
            return count;
        }

        internal string[] TakeDiagnostics()
        {
            var items = new List<string>(); string item;
            while (diagnostics.TryDequeue(out item)) { Interlocked.Decrement(ref diagnosticCount); items.Add(item); }
            return items.ToArray();
        }

        private void Report(string action, int reasons, Exception error)
        {
            if (Interlocked.Increment(ref diagnosticCount) > 32) { Interlocked.Decrement(ref diagnosticCount); return; }
            var native = error as System.ComponentModel.Win32Exception;
            diagnostics.Enqueue(DateTime.UtcNow.ToString("o") + " " + action + " reason=" + reasons +
                                " error=" + (error == null ? 0 : native != null ? native.NativeErrorCode : error.HResult));
        }

        private void SessionChanged(object sender, SessionSwitchEventArgs args)
        {
            if (args.Reason == SessionSwitchReason.SessionUnlock || args.Reason == SessionSwitchReason.SessionLogon ||
                args.Reason == SessionSwitchReason.ConsoleConnect || args.Reason == SessionSwitchReason.RemoteConnect)
                RequestRecovery(InputRecoveryReason.SessionReturn);
        }
        private void PowerChanged(object sender, PowerModeChangedEventArgs args)
        { if (args.Mode == PowerModes.Resume) RequestRecovery(InputRecoveryReason.Resume); }

        private IntPtr OnKeyboard(int code, IntPtr message, IntPtr data)
        {
            try
            {
                if (disposed == 0 && code >= 0 && (message == (IntPtr)0x0100 || message == (IntPtr)0x0104) && IsTypingKey(api.ReadKey(data)))
                    Interlocked.Increment(ref pending);
            }
            catch (Exception error) { Report("callback-failed", (int)InputRecoveryReason.CallbackFault, error); RequestRecovery(InputRecoveryReason.CallbackFault); }
            try { return api.Next(code, message, data); }
            catch (Exception error) { Report("next-failed", (int)InputRecoveryReason.CallbackFault, error); RequestRecovery(InputRecoveryReason.CallbackFault); return IntPtr.Zero; }
        }

        private static bool IsTypingKey(int key)
        {
            if ((key >= 0x30 && key <= 0x5A) || (key >= 0x60 && key <= 0x6F) ||
                (key >= 0xBA && key <= 0xE2)) return true;
            return key == 0x08 || key == 0x09 || key == 0x0D || key == 0x20 || key == 0x2E;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            if (observeSession) { SystemEvents.SessionSwitch -= SessionChanged; SystemEvents.PowerModeChanged -= PowerChanged; }
            Thread thread; Control target;
            lock (workerLock) { thread = worker; target = dispatcher; }
            if (target != null && !target.IsDisposed)
                try { target.BeginInvoke((Action)(() => Application.ExitThread())); } catch (InvalidOperationException) { }
            if (thread != null && thread != Thread.CurrentThread) thread.Join(2000);
            Interlocked.Exchange(ref pending, 0);
        }

        private sealed class NativeHookApi : IKeyboardHookApi
        {
            public IntPtr Install(HookProc proc)
            {
                var result = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
                if (result == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
                return result;
            }
            public void Remove(IntPtr handle)
            {
                if (!UnhookWindowsHookEx(handle))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error != 1404) throw new System.ComponentModel.Win32Exception(error);
                }
            }
            public IntPtr Next(int code, IntPtr message, IntPtr data) { return CallNextHookEx(IntPtr.Zero, code, message, data); }
            public int ReadKey(IntPtr data) { return Marshal.ReadInt32(data); }
            [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc callback, IntPtr module, uint threadId);
            [DllImport("user32.dll", SetLastError = true)] private static extern bool UnhookWindowsHookEx(IntPtr hook);
            [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
            [DllImport("kernel32.dll", CharSet = CharSet.Auto)] private static extern IntPtr GetModuleHandle(string name);
        }
    }

    internal static class PokemonNameLayout
    {
        internal static string[] Split(string name)
        {
            name = (name ?? "").Trim();
            if (name.StartsWith("★ ", StringComparison.Ordinal)) name = name.Substring(2).TrimStart();
            int opening = name.LastIndexOf('(');
            return opening > 0 && name.EndsWith(")", StringComparison.Ordinal)
                ? new[] { name.Substring(0, opening).TrimEnd(), name.Substring(opening + 1, name.Length - opening - 2) }
                : new[] { name, "" };
        }

        internal static string DisplayForm(string form)
        { return form.Contains("사탕공예") ? form.Replace("사탕공예", "").Replace(" · ", "·") : form; }

        // Union of opaque bounds across all 28 original Hoopa frames (both colors,
        // idle and walk). A stable viewport retains motion offsets and source pixels.
        internal static Rectangle SpriteViewport(string key)
        { return key == "hoopa" ? new Rectangle(19, 36, 27, 26) : Rectangle.Empty; }

        internal static float FittedFontSize(Graphics graphics, string value, float preferred, float minimum, float width)
        {
            using (var format = new StringFormat { FormatFlags = StringFormatFlags.NoWrap })
                for (float size = preferred; size >= minimum; size -= .25f)
                    using (var font = new Font("Malgun Gothic", size, FontStyle.Bold))
                        if (graphics.MeasureString(value, font, 10000, format).Width <= width) return size;
            return minimum;
        }
    }

    internal sealed class PixelPictureBox : PictureBox
    {
        public bool FlipHorizontal { get; set; }
        public Rectangle SourceViewport { get; set; }
        internal bool UseLegendPaletteClock { get; set; }
        internal static int LegendPaletteFrame(long utcTicks)
        { return (int)((utcTicks / TimeSpan.TicksPerMillisecond / 50) % 120); }

        public PixelPictureBox()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            if (Image != null && UseLegendPaletteClock)
            {
                // Palette phase must not restart when idle/walk/direction changes.
                lock (Image)
                {
                    Image.SelectActiveFrame(System.Drawing.Imaging.FrameDimension.Time, LegendPaletteFrame(DateTime.UtcNow.Ticks));
                    float scale = Math.Min(Width / (float)Image.Width, Height / (float)Image.Height);
                    int width = (int)Math.Round(Image.Width * scale), height = (int)Math.Round(Image.Height * scale);
                    e.Graphics.DrawImage(Image, new Rectangle((Width - width) / 2, (Height - height) / 2, width, height));
                }
                return;
            }
            if (Image != null && !SourceViewport.IsEmpty)
            {
                ImageAnimator.UpdateFrames(Image);
                Rectangle source = SourceViewport;
                float scale = Math.Min(Width / (float)source.Width, Height / (float)source.Height);
                int width = (int)Math.Round(source.Width * scale), height = (int)Math.Round(source.Height * scale);
                Rectangle target = new Rectangle((Width - width) / 2, (Height - height) / 2, width, height);
                var saved = e.Graphics.Save();
                if (FlipHorizontal) { e.Graphics.TranslateTransform(Width, 0); e.Graphics.ScaleTransform(-1, 1); }
                e.Graphics.DrawImage(Image, target, source, GraphicsUnit.Pixel);
                e.Graphics.Restore(saved);
                return;
            }
            if (!FlipHorizontal) { base.OnPaint(e); return; }
            // PictureBox's GIF frame updates stall when its painter receives a
            // mirrored Graphics transform. Paint normally, then mirror the result.
            using (var frame = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
            using (var frameGraphics = Graphics.FromImage(frame))
            {
                frameGraphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                frameGraphics.PixelOffsetMode = PixelOffsetMode.Half;
                base.OnPaint(new PaintEventArgs(frameGraphics, new Rectangle(Point.Empty, frame.Size)));
                var saved = e.Graphics.Save();
                e.Graphics.TranslateTransform(Width, 0);
                e.Graphics.ScaleTransform(-1, 1);
                e.Graphics.DrawImageUnscaled(frame, Point.Empty);
                e.Graphics.Restore(saved);
            }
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
            Size = new Size(20, 20);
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
            if (glyph == "AUTO_ON" || glyph == "AUTO_OFF")
            {
                bool on = enabled && glyph == "AUTO_ON";
                using (var fill = new SolidBrush(!enabled ? Color.FromArgb(42, 49, 59) : on ? Color.FromArgb(29, 74, 73) : Color.FromArgb(32, 43, 58)))
                    graphics.FillRectangle(fill, 0, 0, bounds.Width, bounds.Height);
                using (var border = new Pen(on ? Color.FromArgb(114, 204, 178) : hovered ? Color.FromArgb(159, 184, 206) : Color.FromArgb(100, 122, 145)))
                    graphics.DrawRectangle(border, 0, 0, bounds.Width - 1, bounds.Height - 1);
                using (var shine = new Pen(Color.FromArgb(on ? 105 : 55, 213, 241, 232)))
                    graphics.DrawLine(shine, 2, 2, bounds.Width - 3, 2);
                using (var font = new Font("Consolas", 7f, FontStyle.Bold))
                using (var autoInk = new SolidBrush(on ? Color.FromArgb(234, 255, 248) : Color.FromArgb(183, 197, 209)))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    graphics.DrawString("AUTO", font, autoInk, new RectangleF(2, pressed ? 2 : 1, bounds.Width - 14, bounds.Height - 2), format);
                if (on)
                {
                    using (var glow = new SolidBrush(Color.FromArgb(73, 96, 237, 194))) graphics.FillEllipse(glow, bounds.Width - 12, 4, 10, 10);
                    using (var light = new SolidBrush(Color.FromArgb(183, 255, 214))) graphics.FillEllipse(light, bounds.Width - 9, 7, 4, 4);
                }
                else
                {
                    using (var socket = new SolidBrush(Color.FromArgb(49, 65, 77))) graphics.FillEllipse(socket, bounds.Width - 9, 7, 4, 4);
                    using (var rim = new Pen(Color.FromArgb(91, 112, 123))) graphics.DrawEllipse(rim, bounds.Width - 9, 7, 4, 4);
                }
                if (focused) ControlPaint.DrawFocusRectangle(graphics, new Rectangle(2, 2, bounds.Width - 4, bounds.Height - 4));
                graphics.Restore(saved);
                return;
            }
            graphics.SmoothingMode = SmoothingMode.None;
            Color top = !enabled ? Color.FromArgb(48, 55, 65) : pressed ? Color.FromArgb(32, 53, 72) : hovered ? Color.FromArgb(89, 128, 154) : Color.FromArgb(65, 87, 112);
            using (var background = new SolidBrush(Color.FromArgb(20, 29, 42))) graphics.FillRectangle(background, 0, 0, bounds.Width, bounds.Height);
            using (var fill = new LinearGradientBrush(new Rectangle(1, 1, bounds.Width - 2, bounds.Height - 2), top, Color.FromArgb(27, 38, 54), 90f)) graphics.FillRectangle(fill, 1, 1, bounds.Width - 2, bounds.Height - 2);
            using (var border = new Pen(enabled && hovered ? Color.FromArgb(178, 222, 236) : Color.FromArgb(113, 137, 160))) graphics.DrawRectangle(border, 0, 0, bounds.Width - 1, bounds.Height - 1);
            using (var shine = new Pen(Color.FromArgb(pressed ? 45 : 115, 220, 239, 255))) graphics.DrawLine(shine, 2, 2, bounds.Width - 3, 2);
            if (pressed) graphics.TranslateTransform(0, 1);
            Color ink = enabled ? Color.FromArgb(240, 248, 255) : Color.FromArgb(118, 128, 139);
            if (glyph == "ball")
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int diameter = Math.Min(bounds.Width, bounds.Height) - 8;
                int ballX = (bounds.Width - diameter) / 2;
                int ballY = (bounds.Height - diameter) / 2;
                int centerY = ballY + diameter / 2;
                using (var red = new SolidBrush(enabled ? Color.FromArgb(239, 91, 97) : Color.FromArgb(124, 106, 111)))
                using (var white = new SolidBrush(ink))
                using (var dark = new Pen(Color.FromArgb(22, 30, 42), 1.25f))
                {
                    graphics.FillPie(red, ballX, ballY, diameter, diameter, 180, 180);
                    graphics.FillPie(white, ballX, ballY, diameter, diameter, 0, 180);
                    graphics.DrawEllipse(dark, ballX, ballY, diameter, diameter);
                    graphics.DrawLine(dark, ballX, centerY, ballX + diameter, centerY);
                    graphics.FillEllipse(white, bounds.Width / 2 - 2, bounds.Height / 2 - 2, 4, 4);
                    graphics.DrawEllipse(dark, bounds.Width / 2 - 2, bounds.Height / 2 - 2, 4, 4);
                }
            }
            else if (glyph == "chevron-down")
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(ink, 2f))
                {
                    pen.StartCap = LineCap.Square;
                    pen.EndCap = LineCap.Square;
                    pen.LineJoin = LineJoin.Miter;
                    graphics.DrawLines(pen, new[] { new Point(bounds.Width / 2 - 4, bounds.Height / 2 - 2), new Point(bounds.Width / 2, bounds.Height / 2 + 2), new Point(bounds.Width / 2 + 4, bounds.Height / 2 - 2) });
                }
            }
            else
            {
                using (var brush = new SolidBrush(ink))
                {
                    graphics.FillRectangle(brush, bounds.Width / 2 - 4, bounds.Height / 2 - 1, 8, 2);
                    if (glyph == "+") graphics.FillRectangle(brush, bounds.Width / 2 - 1, bounds.Height / 2 - 4, 2, 8);
                }
            }
            if (focused) ControlPaint.DrawFocusRectangle(graphics, new Rectangle(2, 2, bounds.Width - 4, bounds.Height - 4), ink, Color.FromArgb(27, 38, 54));
            graphics.Restore(saved);
        }
    }

    internal static class LegendaryFrameRenderer
    {
        private sealed class FramePalette
        {
            public readonly Color Body;
            public readonly Color Signature;
            public FramePalette(int body, int signature) { Body = Rgb(body); Signature = Rgb(signature); }
        }

        // Species colours are the approved 1–5 generation portion of the archived palette board.
        private static readonly Dictionary<int, FramePalette> palettes = new Dictionary<int, FramePalette> {
            { 144, new FramePalette(0xA7DDEB, 0xF1F7F8) }, { 145, new FramePalette(0xF1C944, 0x282B3A) },
            { 146, new FramePalette(0xEA6B42, 0xF8C45D) }, { 150, new FramePalette(0xA99BBC, 0x644887) },
            { 151, new FramePalette(0xEFBACF, 0x81BEDC) }, { 243, new FramePalette(0xD9B451, 0x76569A) },
            { 244, new FramePalette(0xB5503C, 0xE6D2A2) }, { 245, new FramePalette(0x71B9BF, 0x7966AA) },
            { 249, new FramePalette(0xE4E8E8, 0x305B85) }, { 250, new FramePalette(0xD44F43, 0xE8BC59) },
            { 251, new FramePalette(0x89C896, 0xE8A3BC) }, { 377, new FramePalette(0xB69A7E, 0xE18B5A) },
            { 378, new FramePalette(0xBFEFF3, 0x5BA7C3) }, { 379, new FramePalette(0xAAB9BF, 0xE7A255) },
            { 380, new FramePalette(0xE4D9D8, 0xD74658) }, { 381, new FramePalette(0xDDE4EC, 0x3E71BC) },
            { 382, new FramePalette(0x3962A6, 0xE74B5B) }, { 383, new FramePalette(0xC54E3F, 0x2A3034) },
            { 384, new FramePalette(0x4AA66B, 0xD6BC5D) }, { 385, new FramePalette(0xE6E5D8, 0xE5C854) },
            { 386, new FramePalette(0xDF6A45, 0x60C7C8) }, { 480, new FramePalette(0xE5D16A, 0x928179) },
            { 481, new FramePalette(0xE89CA9, 0xD5C06C) }, { 482, new FramePalette(0x7CB7D8, 0xE5C86B) },
            { 483, new FramePalette(0x386AA8, 0xB8D2D9) }, { 484, new FramePalette(0xD7A8C8, 0xE8E7E4) },
            { 485, new FramePalette(0x9C5846, 0xE9A142) }, { 486, new FramePalette(0xE8DEBD, 0x394753) },
            { 487, new FramePalette(0x36333B, 0xD8AF56) }, { 488, new FramePalette(0xD9C5E8, 0xE8D779) },
            { 489, new FramePalette(0x78C8D5, 0xF1E6D7) }, { 490, new FramePalette(0x4E9CC5, 0xE8C96E) },
            { 491, new FramePalette(0x242936, 0xB24350) }, { 492, new FramePalette(0xA6D883, 0xE8A5B8) },
            { 493, new FramePalette(0xF4F1E3, 0xD4B45F) }, { 494, new FramePalette(0xECA765, 0xEDE1C7) },
            { 638, new FramePalette(0x6395B4, 0xD6CBA9) }, { 639, new FramePalette(0xBAA07E, 0x5F4B3D) },
            { 640, new FramePalette(0x6AB283, 0xD8C87D) }, { 641, new FramePalette(0x90AE9E, 0xD7D3CA) },
            { 642, new FramePalette(0x687CAD, 0xE4C55F) }, { 643, new FramePalette(0xF2EDE5, 0xEBC172) },
            { 644, new FramePalette(0x2D3745, 0x527BAF) }, { 645, new FramePalette(0xC78B5D, 0xECE3D2) },
            { 646, new FramePalette(0xA7C5D9, 0x656987) }, { 647, new FramePalette(0x64AFBE, 0xD75F62) },
            { 648, new FramePalette(0xD7C3B1, 0x69ABC5) }, { 649, new FramePalette(0x92789B, 0xC55E79) },
            { 716, new FramePalette(0x3A587B, 0xD8CA90) }, { 717, new FramePalette(0x252C37, 0xB43F4C) },
            { 718, new FramePalette(0x4C8567, 0x272D34) }, { 719, new FramePalette(0xE6D5E2, 0x90D3DB) },
            { 720, new FramePalette(0xC29783, 0x6F4FA0) }, { 721, new FramePalette(0xB75F3D, 0x3997B3) },
            { 772, new FramePalette(0x777887, 0xC7B783) }, { 773, new FramePalette(0xD3D5D0, 0xB75C61) },
            { 785, new FramePalette(0xE4C34E, 0x34333E) }, { 786, new FramePalette(0xD78BB7, 0x674D86) },
            { 787, new FramePalette(0xB74C4D, 0x35383A) }, { 788, new FramePalette(0x735D98, 0x80C6CF) },
            { 789, new FramePalette(0x9C8EBD, 0x86B9D4) }, { 790, new FramePalette(0xC5A35A, 0x385B90) },
            { 791, new FramePalette(0xE5E2D2, 0xC49243) }, { 792, new FramePalette(0x343B5C, 0xB59DD1) },
            { 800, new FramePalette(0x333442, 0x9382C1) }, { 801, new FramePalette(0xC9CDCE, 0xD17F92) },
            { 802, new FramePalette(0x464656, 0xB47DAF) }, { 807, new FramePalette(0xD6C34E, 0x34425C) },
            { 808, new FramePalette(0xC4D2D3, 0xD19A62) }, { 809, new FramePalette(0xAEB8B9, 0xB7744C) },
            { 888, new FramePalette(0xB6B7C6, 0xD9B74F) },
            { 889, new FramePalette(0xC7A09E, 0x617FC8) },
            { 890, new FramePalette(0x605B68, 0xDA789B) },
            { 891, new FramePalette(0xB6A487, 0x6296B5) },
            { 892, new FramePalette(0xA78C75, 0xC95655) },
            { 893, new FramePalette(0x738472, 0xE16D6B) },
            { 894, new FramePalette(0xD1BB74, 0x3FC4B0) },
            { 895, new FramePalette(0x9D7775, 0x7AC1C1) },
            { 896, new FramePalette(0xBFC9D4, 0xD2AE6A) },
            { 897, new FramePalette(0x8D7C9F, 0x6BD0C1) },
            { 898, new FramePalette(0xA9B6A8, 0xE7A9C0) },
            { 905, new FramePalette(0xC8ABC0, 0xD9B765) },
            { 1001, new FramePalette(0x797E62, 0xCA6560) },
            { 1002, new FramePalette(0xB3C9D0, 0xE2A86B) },
            { 1003, new FramePalette(0xA18C6D, 0x609DA7) },
            { 1004, new FramePalette(0xB08765, 0xE0C45B) },
            { 1007, new FramePalette(0xB47A68, 0x68C4AC) },
            { 1008, new FramePalette(0x8398BD, 0xED7DA9) },
            { 1014, new FramePalette(0x938081, 0x84C896) },
            { 1015, new FramePalette(0x9D9AB5, 0xE8B553) },
            { 1016, new FramePalette(0xB3A6AC, 0x65B9C4) },
            { 1017, new FramePalette(0xA9A776, 0xE15862) },
            { 1024, new FramePalette(0xC9D5DA, 0xE8ACCA) },
            { 1025, new FramePalette(0xB8A4AD, 0xD9B85B) }
        };
        private static readonly Dictionary<string, FramePalette> formPalettes = new Dictionary<string, FramePalette>(StringComparer.Ordinal) {
            { "necrozma_dusk", new FramePalette(0x6A6258, 0xDBBC75) },
            { "necrozma_dawn", new FramePalette(0x354B70, 0x91AEDD) },
            { "meloetta_pirouette", new FramePalette(0xB77C56, 0xEAC68E) },
            { "xerneas_active", new FramePalette(0x688CAB, 0xE0C174) },
            { "zygarde_complete", new FramePalette(0x566E60, 0xA1D45B) },
            { "necrozma_ultra", new FramePalette(0xD5C595, 0xF3E6BD) },
            { "zacian_crowned", new FramePalette(0x749DBA, 0xD8C283) },
            { "zamazenta_crowned", new FramePalette(0xA77988, 0xD7BB7D) },
            { "eternatus_eternamax", new FramePalette(0x735A8C, 0xD2789B) },
            { "terapagos_terastal", new FramePalette(0x8FBCC5, 0xD8DAA2) },
            { "terapagos_stellar", new FramePalette(0xB5C7C9, 0xDAC99D) }
        };
        private static readonly HashSet<int> superLegendaries = new HashSet<int> { 150, 249, 250, 382, 383, 384, 483, 484, 487, 643, 644, 646, 716, 717, 718, 791, 792, 800, 888, 889, 890, 898, 1007, 1008, 1024 };
        private static readonly Dictionary<string, Color> typeInlays = new Dictionary<string, Color>(StringComparer.Ordinal) {
            { "normal", Rgb(0xB4B2A6) }, { "fighting", Rgb(0xB45E48) }, { "flying", Rgb(0x8FA9CC) },
            { "poison", Rgb(0xA56BBB) }, { "ground", Rgb(0xB99465) }, { "rock", Rgb(0xA9976F) },
            { "bug", Rgb(0x84A85C) }, { "ghost", Rgb(0x7765AC) }, { "steel", Rgb(0x97ABB5) },
            { "fire", Rgb(0xE4774A) }, { "water", Rgb(0x5C9FD1) }, { "grass", Rgb(0x70B478) },
            { "electric", Rgb(0xE3C749) }, { "psychic", Rgb(0xC779AF) }, { "ice", Rgb(0x80CFDA) },
            { "dragon", Rgb(0x7765C5) }, { "dark", Rgb(0x656574) }, { "fairy", Rgb(0xE1A9C5) }
        };
        private static Color Rgb(int rgb) { return Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

        internal static bool TryGetColors(PokemonSpecies species, out Color body, out Color signature)
        {
            FramePalette palette;
            if (species != null && species.IsRare &&
                (formPalettes.TryGetValue(species.Key, out palette) || palettes.TryGetValue(species.Number, out palette)))
            {
                body = palette.Body;
                signature = palette.Signature;
                return true;
            }
            body = Color.Empty;
            signature = Color.Empty;
            return false;
        }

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
            if (species == null || !species.IsRare) return false;
            if (species.Number == 493 && arceusReward)
            {
                DrawArceusReward(graphics, card);
                return true;
            }
            if (species.Number != 144 || species.Generation == 8)
            {
                FramePalette palette;
                if (!formPalettes.TryGetValue(species.Key, out palette) && !palettes.TryGetValue(species.Number, out palette)) return false;
                DrawMaterialFrame(graphics, card, species, palette);
                return true;
            }
            return DrawArticunoFrame(graphics, card);
        }

        private static bool DrawArticunoFrame(Graphics graphics, Rectangle card)
        {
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

        private static void DrawMaterialFrame(Graphics graphics, Rectangle card, PokemonSpecies species, FramePalette palette)
        {
            bool jewel = species.Rarity == "mythical";
            bool faceted = !jewel && superLegendaries.Contains(species.Number);
            int width = faceted ? 6 : jewel ? 5 : 4;
            Color light = ControlPaint.LightLight(palette.Body);
            Color shade = ControlPaint.Dark(palette.Body, .55f);
            Color accent = palette.Signature;
            var oldSmoothing = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                using (var outer = Chamfer(card, 6))
                using (var inner = Chamfer(Rectangle.Inflate(card, -width, -width), Math.Max(2, 6 - width)))
                using (var ring = new GraphicsPath(FillMode.Alternate))
                using (var metal = new LinearGradientBrush(card, light, shade, LinearGradientMode.ForwardDiagonal))
                using (var outerEdge = new Pen(Color.FromArgb(210, light), 1f))
                using (var innerEdge = new Pen(Color.FromArgb(200, shade), 1f))
                {
                    ring.AddPath(outer, false);
                    ring.AddPath(inner, false);
                    metal.InterpolationColors = new ColorBlend {
                        Colors = faceted
                            ? new[] { light, palette.Body, shade, accent, shade, light }
                            : jewel
                                ? new[] { light, palette.Body, shade, palette.Body, accent, light }
                                : new[] { light, palette.Body, shade, palette.Body, light, light },
                        Positions = new[] { 0f, .18f, .38f, .59f, .82f, 1f }
                    };
                    graphics.FillPath(metal, ring);
                    graphics.DrawPath(outerEdge, outer);
                    graphics.DrawPath(innerEdge, inner);
                }

                // The small inset on the top edge carries the Pokemon's type colour.
                Color firstType;
                Color lastType;
                if (species.Types.Length == 0 || !typeInlays.TryGetValue(species.Types[0], out firstType)) firstType = palette.Body;
                if (species.Types.Length < 2 || !typeInlays.TryGetValue(species.Types[species.Types.Length - 1], out lastType)) lastType = firstType;
                var inlay = new[] {
                    new Point(card.X + 115, card.Y), new Point(card.X + 133, card.Y),
                    new Point(card.X + 129, card.Y + 6), new Point(card.X + 119, card.Y + 6)
                };
                using (var typeBrush = new LinearGradientBrush(new Rectangle(card.X + 115, card.Y, 18, 6), firstType, lastType, LinearGradientMode.Horizontal))
                using (var inlayEdge = new Pen(Color.FromArgb(215, light), 1f))
                {
                    graphics.FillPolygon(typeBrush, inlay);
                    graphics.DrawPolygon(inlayEdge, inlay);
                }

                if (faceted)
                {
                    using (var facetPen = new Pen(Color.FromArgb(135, accent), 1f))
                    {
                        graphics.DrawLine(facetPen, card.X + 7, card.Y + 1, card.X + 2, card.Y + 7);
                        graphics.DrawLine(facetPen, card.Right - 8, card.Bottom - 2, card.Right - 3, card.Bottom - 8);
                    }
                }
                else if (jewel)
                {
                    using (var gem = new SolidBrush(Color.FromArgb(230, accent)))
                    using (var glint = new Pen(Color.FromArgb(190, light), 1f))
                    {
                        graphics.FillPolygon(gem, Diamond(card.X + 9, card.Y + 9));
                        graphics.FillPolygon(gem, Diamond(card.Right - 10, card.Bottom - 10));
                        graphics.DrawLine(glint, card.X + 9, card.Y + 7, card.X + 9, card.Y + 9);
                    }
                }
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

    internal static class LegendArceusThemeCycle
    {
        // Theme 9 is Hisui, 10 is Paldea. Never include the egg theme.
        private static readonly int[] order = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
        internal static void Sample(double elapsedSeconds, out int current, out int next, out float blend)
        {
            double phase = Math.Max(0, elapsedSeconds) % (order.Length * 8.0);
            int index = (int)(phase / 8);
            current = order[index]; next = order[(index + 1) % order.Length];
            double transition = Math.Max(0, (phase % 8 - 5) / 3);
            blend = (float)(transition * transition * (3 - 2 * transition));
        }
    }

    // Persistent pixel points; opaque colors avoid color-key magenta fringes.
    internal sealed class LegendArceusAura
    {
        private readonly DateTime appearedAt;
        private static readonly Color[] prism = {
            Color.FromArgb(164, 215, 238), Color.FromArgb(181, 227, 192),
            Color.FromArgb(235, 219, 155), Color.FromArgb(238, 184, 192),
            Color.FromArgb(207, 187, 235), Color.FromArgb(166, 228, 224)
        };
        internal LegendArceusAura(DateTime now) { appearedAt = now; }
        internal static bool Supports(PokemonSpecies species)
        { return species != null && species.Key == "arceus_legend"; }
        private static Point Orbit(Point center, double angle, double radius, double flatten)
        {
            return new Point((int)Math.Round(center.X + Math.Cos(angle) * radius),
                (int)Math.Round(center.Y + 8 + Math.Sin(angle) * radius * flatten + Math.Cos(angle) * 3));
        }
        internal void Draw(Graphics graphics, Point center, DateTime now, bool shinyBurst)
        {
            double seconds = now.Ticks / (double)TimeSpan.TicksPerSecond;
            double entrance = Math.Max(0, 1 - Math.Max(0, (now - appearedAt).TotalSeconds) / 1.4);
            var saved = graphics.Save();
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.SetClip(new Rectangle(0, 82, 260, 58), CombineMode.Intersect);
            try
            {
                // Only orbiting points: no continuous halo around the sprite.
                int count = shinyBurst ? 3 : 6;
                for (int i = 0; i < count; i++)
                {
                    double angle = seconds * Math.PI / 4 + i * Math.PI * 2 / count;
                    Point point = Orbit(center, angle, 29 + entrance * 3, .49);
                    Color tint = prism[(i + (int)(seconds % 6)) % prism.Length];
                    using (var color = new SolidBrush(tint))
                    using (var white = new SolidBrush(Color.FromArgb(255, 247, 214)))
                    {
                        graphics.FillRectangle(color, point.X - 1, point.Y - 1, 3, 3);
                        graphics.FillRectangle(white, point.X, point.Y, 1, 1);
                        if (entrance > .25 || Math.Sin(seconds * 2.1 + i) > .65)
                        {
                            graphics.FillRectangle(color, point.X, point.Y - 2, 1, 1);
                            graphics.FillRectangle(color, point.X, point.Y + 2, 1, 1);
                            graphics.FillRectangle(color, point.X - 2, point.Y, 1, 1);
                            graphics.FillRectangle(color, point.X + 2, point.Y, 1, 1);
                        }
                    }
                }
            }
            finally { graphics.Restore(saved); }
        }
    }

    internal sealed class LegendaryEntranceParticles
    {
        private const int LifetimeMs = 1750;
        private readonly DateTime startedAt;
        private readonly PokemonSpecies species;
        private readonly Color body;
        private readonly Color signature;
        private readonly int count;

        internal LegendaryEntranceParticles(PokemonSpecies species, DateTime now)
        {
            if (species == null || !species.IsRare) throw new ArgumentException("A rare Pokemon is required.", "species");
            this.species = species;
            startedAt = now;
            LegendaryFrameRenderer.TryGetColors(species, out body, out signature);
            count = species.Rarity == "legendary" ? 12 : species.Rarity == "mythical" ? 10 : 8;
        }

        internal bool IsActive(DateTime now) { return (now - startedAt).TotalMilliseconds < LifetimeMs; }

        internal void Draw(Graphics graphics, Point center, DateTime now, bool shinyActive)
        {
            int elapsed = (int)(now - startedAt).TotalMilliseconds;
            if (elapsed < 0 || elapsed >= LifetimeMs) return;
            int visibleCount = shinyActive ? count / 2 : count;
            var saved = graphics.Save();
            graphics.SmoothingMode = SmoothingMode.None;
            // Keep the effect below the card and inside the 142px-high pet window.
            graphics.SetClip(new Rectangle(0, 82, 260, 58), CombineMode.Intersect);
            try
            {
                for (int i = 0; i < visibleCount; i++)
                {
                    float progress = (elapsed - i * 47) / 1250f;
                    if (progress < 0 || progress >= 1) continue;
                    double angle = (i + .28 + (species.Number % 11) * .07) * Math.PI * 2 / visibleCount;
                    float radius = 13f + progress * (23 + (species.Number + i * 7) % 12);
                    int x = (int)Math.Round(center.X + Math.Cos(angle) * radius);
                    int y = (int)Math.Round(center.Y + Math.Sin(angle) * radius * .53 - progress * 8);
                    Color baseColor = i % 3 == 0 ? signature : body;
                    Color tint = ControlPaint.Light(baseColor, i % 3 == 1 ? .55f : .25f);
                    DrawMark(graphics, x, y, tint, Motif(species));
                }
            }
            finally { graphics.Restore(saved); }
        }

        private static int Motif(PokemonSpecies pokemon)
        {
            switch (pokemon.Number)
            {
                case 144: case 378: return 0; // ice crystal
                case 145: case 243: return 1; // lightning
                case 146: case 244: case 250: case 383: case 485: return 2; // ember
                case 150: return 3; // angular psychic cut
                case 151: case 251: return 4; // round aura
            }
            string type = pokemon.Types.Length == 0 ? "" : pokemon.Types[0];
            switch (type)
            {
                case "electric": return 1;
                case "fire": return 2;
                case "psychic": case "fairy": case "water": return 4;
                case "ice": return 0;
                default: return 5; // small gem shard
            }
        }

        private static void DrawMark(Graphics graphics, int x, int y, Color color, int motif)
        {
            using (var brush = new SolidBrush(color))
            {
                switch (motif)
                {
                    case 0: // six-point ice pixel crystal
                        graphics.FillRectangle(brush, x, y - 3, 1, 7);
                        graphics.FillRectangle(brush, x - 3, y, 7, 1);
                        graphics.FillRectangle(brush, x - 2, y - 2, 1, 1);
                        graphics.FillRectangle(brush, x + 2, y + 2, 1, 1);
                        break;
                    case 1: // small lightning kink
                        graphics.FillPolygon(brush, new[] { new Point(x + 1, y - 4), new Point(x - 2, y),
                            new Point(x, y), new Point(x - 1, y + 4), new Point(x + 3, y - 1), new Point(x + 1, y - 1) });
                        break;
                    case 2: // rising ember
                        graphics.FillPolygon(brush, new[] { new Point(x, y - 4), new Point(x + 2, y),
                            new Point(x + 1, y + 3), new Point(x - 2, y + 2), new Point(x - 1, y - 1) });
                        break;
                    case 3: // psychic cut
                        graphics.FillRectangle(brush, x - 2, y + 2, 2, 1);
                        graphics.FillRectangle(brush, x, y, 2, 1);
                        graphics.FillRectangle(brush, x + 2, y - 2, 2, 1);
                        break;
                    case 4: // small round aura
                        graphics.FillRectangle(brush, x - 1, y - 2, 3, 1);
                        graphics.FillRectangle(brush, x - 2, y - 1, 1, 3);
                        graphics.FillRectangle(brush, x + 2, y - 1, 1, 3);
                        graphics.FillRectangle(brush, x - 1, y + 2, 3, 1);
                        break;
                    default: // faceted mote
                        graphics.FillPolygon(brush, new[] { new Point(x, y - 3), new Point(x + 2, y),
                            new Point(x, y + 3), new Point(x - 2, y) });
                        break;
                }
            }
        }
    }

    internal sealed partial class PetWindow : Form
    {
        private readonly string basePath = AppDomain.CurrentDomain.BaseDirectory;
        private string statePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pokechi", "state.txt");
        partial void InitializeCloud(bool enabled);
        partial void SaveCloudProgress();
        partial void RestoreCloudSelection();
        partial void StopCloud();
        private readonly PokemonCatalog catalog;
        private readonly int[] required = { 500, 1000, 2000, 0 };
        private readonly PixelPictureBox sprite = new PixelPictureBox();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly Image[] cardThemes = new Image[11];
        private readonly System.Windows.Forms.Timer saveTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer walkTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer inputTimer = new System.Windows.Forms.Timer { Interval = 100 };
        private KeyboardHook keyboard;
        private string inputHealthPath;
        private bool runtimeStopped;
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
        private LegendaryEntranceParticles legendaryParticles;
        private LegendArceusAura legendAura;
        private DateTime? legendThemeStartedAt;
        private static readonly Rectangle autoRerollButtonBounds = new Rectangle(133, 11, 40, 20);
        private static readonly Rectangle newPokemonButtonBounds = new Rectangle(176, 11, 20, 20);
        private static readonly Rectangle dexButtonBounds = new Rectangle(199, 11, 20, 20);
        private static readonly Rectangle minimizeButtonBounds = new Rectangle(222, 11, 20, 20);
        private readonly ToolTip actionToolTip = new ToolTip();
        private PetActionButton autoRerollButton;
        private DateTime? autoRerollAt;
        private bool choosingNewPokemon;
        internal const int AutoRerollDelaySeconds = 5;

        public PetWindow() : this(AppDomain.CurrentDomain.BaseDirectory, PokemonCatalog.SavePath(AppDomain.CurrentDomain.BaseDirectory, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pokechi")), true) { }

        internal PetWindow(string assetRoot, string savePath, bool enableKeyboard)
        {
            basePath = assetRoot;
            statePath = savePath;
            catalog = new PokemonCatalog(basePath);
            if (catalog.HasGen5 && enableKeyboard && File.Exists(statePath) &&
                string.Equals(Path.GetFullPath(statePath), Path.GetFullPath(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pokechi", "state.txt")),
                    StringComparison.OrdinalIgnoreCase))
            {
                string backup = Path.Combine(Path.GetDirectoryName(statePath), "state.pre-gen5.bak");
                if (!File.Exists(backup)) File.Copy(statePath, backup);
            }
            state = PetState.Load(statePath, catalog);
            LoadCardThemes();
            Text = catalog.Gen5Only ? "Pokechi — 5세대 테스트" : "Pokechi";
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
            AddActionButton(minimizeButtonBounds, "chevron-down", "최소화", HideToTray);
            autoRerollButton = new PetActionButton("AUTO_OFF") { Bounds = autoRerollButtonBounds, TabIndex = 4 };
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
            var recoverInput = menu.Items.Add("입력 연결 복구", null, delegate {
                if (keyboard != null) keyboard.RequestRecovery(InputRecoveryReason.Manual);
            });
            recoverInput.Enabled = enableKeyboard;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("종료", null, delegate { Close(); });

            tray.Text = "Pokechi - 모든 앱의 타이핑에 반응 중";
            tray.Icon = (Icon)Icon.Clone();
            tray.ContextMenuStrip = menu;
            ContextMenuStrip = menu;
            tray.Visible = true;
            tray.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) RestoreWindow(); };
#if POKECHI_LOCAL
            if (enableKeyboard) InitializeReleaseMenus();
#else
            InitializeCloud(enableKeyboard);
#endif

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
                inputHealthPath = Path.Combine(Path.GetDirectoryName(statePath), "input-health.log");
                WriteInputDiagnostic(DateTime.UtcNow.ToString("o") + " start build=" + typeof(PetWindow).Assembly.ManifestModule.ModuleVersionId);
                inputTimer.Tick += delegate {
                    keyboard.Maintain();
                    ApplyPendingInput(256);
                    foreach (string diagnostic in keyboard.TakeDiagnostics()) WriteInputDiagnostic(diagnostic);
                };
                inputTimer.Start();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            PokemonSpecies activeSpecies = state.Stage == 0 ? null : catalog.Get(state.ActiveKey);
            int theme = activeSpecies == null ? 0 : activeSpecies.ThemeIndex;
            string name = activeSpecies == null ? "알이 부화하는 중" : activeSpecies.Name;
            string stageText = state.Stage == 0 ? "알" : "성장 " + state.Stage + "단계";
            bool canEvolve = state.Stage == 0 || state.Stage < catalog.GetPath(state.ActivePath).Keys.Length;
            float ratio = state.CanGain == 0 || !canEvolve ? 1f : Math.Min(1f, state.Xp / (float)required[state.Stage]);
            string progressLabel = state.CanGain == 0 ? "감상 중" : (!canEvolve ? "성장 완료" : state.Xp + " / " + required[state.Stage]);
            int nextTheme = theme;
            float themeBlend = 0;
            if (LegendArceusAura.Supports(activeSpecies) && legendThemeStartedAt.HasValue)
                LegendArceusThemeCycle.Sample((DateTime.UtcNow - legendThemeStartedAt.Value).TotalSeconds,
                    out theme, out nextTheme, out themeBlend);
            DrawInfoCard(e.Graphics, cardThemes[theme], name, state.ActiveShiny, stageText, state.Total, ratio, progressLabel,
                activeSpecies, LegendaryFrameRenderer.HasArceusReward(state.DiscoveredKeys), cardThemes[nextTheme], themeBlend);
            if (legendAura != null)
                legendAura.Draw(e.Graphics, new Point(sprite.Left + sprite.Width / 2, sprite.Top + sprite.Height / 2), DateTime.UtcNow, shinySparkles != null);
            if (legendaryParticles != null)
                legendaryParticles.Draw(e.Graphics, new Point(sprite.Left + sprite.Width / 2, sprite.Top + sprite.Height / 2),
                    DateTime.UtcNow, shinySparkles != null);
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
            DrawInfoCard(graphics, theme, name, shiny, stageText, total, ratio, progressLabel, species, arceusReward, null, 0);
        }

        internal static void DrawInfoCard(Graphics graphics, Image theme, string name, bool shiny, string stageText, long total, float ratio, string progressLabel, PokemonSpecies species, bool arceusReward, Image nextTheme, float themeBlend)
        {
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            var card = new Rectangle(5, 5, 248, 74);
            if (theme != null)
            {
                var previousInterpolation = graphics.InterpolationMode;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(theme, card);
                if (nextTheme != null && themeBlend > 0)
                {
                    using (var attributes = new System.Drawing.Imaging.ImageAttributes())
                    {
                        var matrix = new System.Drawing.Imaging.ColorMatrix();
                        matrix.Matrix33 = Math.Min(1, themeBlend);
                        attributes.SetColorMatrix(matrix);
                        graphics.DrawImage(nextTheme, card, 0, 0, nextTheme.Width, nextTheme.Height, GraphicsUnit.Pixel, attributes);
                    }
                }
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
            string[] nameLines = PokemonNameLayout.Split(name);
            nameLines[1] = PokemonNameLayout.DisplayForm(nameLines[1]);
            using (var title = new Font("Malgun Gothic", PokemonNameLayout.FittedFontSize(graphics,
                nameLines[0], nameLines[0].Length > 6 ? 8f : 10.5f, 6f, shiny ? 91 : 104), FontStyle.Bold))
            using (var small = new Font("Malgun Gothic", 7.5f, FontStyle.Bold))
            using (var formFont = new Font("Malgun Gothic", PokemonNameLayout.FittedFontSize(graphics,
                nameLines[1], 7.5f, 5.5f, 104), FontStyle.Bold))
            using (var white = new SolidBrush(Color.White))
            using (var shinyGold = new SolidBrush(Color.FromArgb(255, 219, 93)))
            using (var gray = new SolidBrush(Color.FromArgb(174, 188, 211)))
            {
                using (var format = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                {
                    if (shiny) graphics.DrawString("★", small, shinyGold, new RectangleF(19, 10, 13, 17), format);
                    graphics.DrawString(nameLines[0], title, shiny ? shinyGold : white,
                        new RectangleF(shiny ? 32 : 19, nameLines[1].Length > 0 ? 9 : 11, shiny ? 91 : 104, 21), format);
                    if (nameLines[1].Length > 0)
                        graphics.DrawString(nameLines[1], formFont, shiny ? shinyGold : gray, new RectangleF(19, 26, 104, 12), format);
                }
                using (var format = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    graphics.DrawString(stageText + " · 누적 " + total.ToString("N0"), small, gray, new RectangleF(20, 38, 159, 16), format);
            }
            DrawPixelButton(graphics, newPokemonButtonBounds, "+");
            DrawPokedexButton(graphics, dexButtonBounds);
            DrawPixelButton(graphics, minimizeButtonBounds, "chevron-down");
            PetActionButton.Draw(graphics, autoRerollButtonBounds, "AUTO_OFF", false, false, true, false);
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
            string[] names = { "egg-center-v2.png", "gen1-version-v2.png", "gen2-version-v2.png", "gen3-oras-v3.png", "gen4-version-v2.png", "gen5-black-white.png", "gen6-xy.png", "gen7-sun-moon.png", "gen8-sword-shield.png", "legends-arceus.png", "gen9-scarlet-violet.png" };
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

        private void ApplyPendingInput(int maximum)
        {
            if (keyboard == null) return;
            int count = keyboard.TakePending(maximum);
            for (int index = 0; index < count; index++) OnTyped();
        }

        private void WriteInputDiagnostic(string line)
        {
            try
            {
                // Connection events only. Never write keys, typed content, app names or input counts.
                if (File.Exists(inputHealthPath) && new FileInfo(inputHealthPath).Length > 32768)
                    File.WriteAllText(inputHealthPath, "");
                File.AppendAllText(inputHealthPath, line + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void UpdateSprite()
        {
            int size = state.Stage == 0 ? 32 : state.ActiveKey.IndexOf("totem", StringComparison.OrdinalIgnoreCase) >= 0 ? 58 : 50;
            sprite.Size = new Size(size, size);
            sprite.Location = new Point((ClientSize.Width - size) / 2, state.Stage == 0 ? 87 : 84);
            isIdle = false;
            nextIdleAt = DateTime.UtcNow.AddMilliseconds(motionRandom.Next(3500, 7500));
            walkDirection = 1;
            ChangeAnimation(state.Stage > 0);
            sprite.FlipHorizontal = false;
            shinySparkles = state.Stage > 0 && state.ActiveShiny ? new ShinySparkles(motionRandom, DateTime.UtcNow) : null;
            PokemonSpecies activeSpecies = state.Stage > 0 ? catalog.Get(state.ActiveKey) : null;
            legendAura = LegendArceusAura.Supports(activeSpecies) ? new LegendArceusAura(DateTime.UtcNow) : null;
            if (legendAura == null) legendThemeStartedAt = null;
            else if (!legendThemeStartedAt.HasValue) legendThemeStartedAt = DateTime.UtcNow;
            legendaryParticles = activeSpecies != null && activeSpecies.IsRare && legendAura == null
                ? new LegendaryEntranceParticles(activeSpecies, DateTime.UtcNow) : null;
            Invalidate();
        }

        private void ChangeAnimation(bool walking)
        {
            string path = state.Stage == 0
                ? Path.Combine(basePath, "assets", "pokeball.gif")
                : catalog.Sprite(state.ActiveKey, walking, state.ActiveShiny, walkDirection);
            if (sprite.Image != null) sprite.Image.Dispose();
            if (File.Exists(path)) sprite.Image = Image.FromFile(path);
            sprite.UseLegendPaletteClock = state.Stage > 0 && state.ActiveKey == "arceus_legend";
            sprite.SourceViewport = state.Stage == 0 ? Rectangle.Empty : PokemonNameLayout.SpriteViewport(state.ActiveKey);
            sprite.Invalidate();
        }

        private void WalkStep()
        {
            if (state.Stage == 0 || dragging || !Visible || WindowState == FormWindowState.Minimized) return;
            if (sprite.UseLegendPaletteClock) sprite.Invalidate();
            if (legendAura != null) Invalidate();
            DateTime now = DateTime.UtcNow;
            if (legendaryParticles != null && !legendaryParticles.IsActive(now)) legendaryParticles = null;
            if (legendaryParticles != null) Invalidate();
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
                    sprite.FlipHorizontal = !catalog.HasNativeLeft(state.ActiveKey, state.ActiveShiny) &&
                        FlipWalkSpriteForDirection(state.ActiveKey, walkDirection);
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
            int oldDirection = walkDirection;
            int next = sprite.Left + walkDirection;
            if (next <= minX) { next = minX; walkDirection = 1; }
            else if (next >= maxX) { next = maxX; walkDirection = -1; }
            sprite.Left = next;
            bool nativeLeft = catalog.HasNativeLeft(state.ActiveKey, state.ActiveShiny);
            if (nativeLeft && oldDirection != walkDirection) ChangeAnimation(true);
            sprite.FlipHorizontal = nativeLeft ? false : FlipWalkSpriteForDirection(state.ActiveKey, walkDirection);
            sprite.Invalidate();
            Invalidate();
        }

        internal static bool FlipWalkSpriteForDirection(string key, int direction)
        {
            // Amoonguss's BW front-motion source has the opposite horizontal
            // orientation from the other walking sprites.
            bool sourceFacesLeft = string.Equals(key, "amoonguss", StringComparison.OrdinalIgnoreCase);
            return (direction < 0) != sourceFacesLeft;
        }

        private void ResetPokemon()
        {
            bool shiny;
            PokemonSpecies next = catalog.Draw(state.DiscoveredKeys, state.ShinyKeys, out shiny);
            if (next == null)
            {
                MessageBox.Show("도감의 일반색과 이로치 모습을 모두 발견했습니다!", "Pokechi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            choosingNewPokemon = true;
            DialogResult choice;
            try { choice = MessageBox.Show(this, "현재 포켓몬은 보관하고 새로운 몬스터볼을 받을까요?\n일반색과 이로치는 각각 한 번씩 발견할 수 있습니다.", "Pokechi", MessageBoxButtons.YesNo, MessageBoxIcon.Question); }
            finally { choosingNewPokemon = false; }
            if (choice != DialogResult.Yes) return;
            RememberProgress();
            if (!TrySaveState()) return;
            StartNextPokemon(next, shiny);
        }

        private void StartNextPokemon(PokemonSpecies next, bool shiny)
        {
            CancelAutoReroll();
            state.Stage = 0;
            state.Xp = 0;
            state.ActiveKey = "";
            state.ActiveShiny = false;
            state.HatchKey = next.Key;
            state.HatchShiny = shiny;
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
            autoRerollButton.Glyph = state.AutoReroll ? "AUTO_ON" : "AUTO_OFF";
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
            bool shiny;
            var next = catalog.Draw(state.DiscoveredKeys, state.ShinyKeys, out shiny);
            if (next == null) { CancelAutoReroll(); SaveState(); return; }
            StartNextPokemon(next, shiny);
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
            if (wasHidden && state.Stage > 0)
            {
                PokemonSpecies activeSpecies = catalog.Get(state.ActiveKey);
                if (activeSpecies != null && activeSpecies.IsRare)
                {
                    if (LegendArceusAura.Supports(activeSpecies)) legendAura = new LegendArceusAura(DateTime.UtcNow);
                    else legendaryParticles = new LegendaryEntranceParticles(activeSpecies, DateTime.UtcNow);
                    Invalidate();
                }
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
            pokedex.TopMost = true;
            if (!pokedex.Visible) pokedex.Show();
            if (pokedex.WindowState == FormWindowState.Minimized) pokedex.WindowState = FormWindowState.Normal;
            pokedex.Activate();
        }

        private void RememberProgress()
        {
            if (state.CanGain == 0 || state.Stage == 0) return;
            var progress = new PokemonProgress { Key = state.ActiveKey, Xp = state.Xp, IsShiny = state.ActiveShiny };
            state.Progress[state.ActivePath] = progress;
            state.ColorProgress[PetState.ColorProgressId(state.ActivePath, state.ActiveShiny)] = progress;
        }

        private void SelectPokemonFromPokedex(string key, bool shiny)
        {
            if (catalog.Gen5Only && (catalog.Get(key) == null || catalog.Get(key).Generation != 5)) return;
            if (!state.DiscoveredKeys.Contains(key)) return;
            CancelAutoReroll();
            RememberProgress();
            if (!TrySaveState()) return;
            bool selectedShiny = shiny && state.ShinyKeys.Contains(key);
            EvolutionPath path = null;
            PokemonProgress progress = null;
            foreach (EvolutionPath candidate in catalog.Paths)
            {
                PokemonProgress raised;
                if (candidate.IndexOf(key) >= 0 &&
                    state.ColorProgress.TryGetValue(PetState.ColorProgressId(candidate.Id, selectedShiny), out raised) && raised.Key == key)
                { path = candidate; progress = raised; break; }
            }
            if (path == null)
            {
                path = catalog.PickPath(key, state.ActivePath);
                state.ColorProgress.TryGetValue(PetState.ColorProgressId(path.Id, selectedShiny), out progress);
            }
            state.ActivePath = path.Id;
            state.ActiveKey = key;
            state.ActiveShiny = selectedShiny;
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
            RestoreCloudSelection();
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
            try { ApplyPendingInput(int.MaxValue); SaveCloudProgress(); state.Save(statePath); dirty = false; return true; } catch { return false; }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!TrySaveState())
            {
                e.Cancel = true;
                MessageBox.Show("진행 기록을 저장하지 못했습니다. 저장 경로를 확인한 뒤 다시 종료해 주세요.",
                    "Pokechi 저장 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            // Windows can ask whether shutdown is allowed, then cancel it.
            // Keep the running app intact until closure is actually confirmed.
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            StopRuntime();
            base.OnFormClosed(e);
        }

        private void StopRuntime()
        {
            if (runtimeStopped) return;
            runtimeStopped = true;
            saveTimer.Stop();
            inputTimer.Stop();
            StopCloud();
            walkTimer.Stop();
            actionToolTip.Dispose();
            if (keyboard != null) keyboard.Dispose();
            if (pokedex != null && !pokedex.IsDisposed) pokedex.Close();
            foreach (Image theme in cardThemes) if (theme != null) theme.Dispose();
            tray.Visible = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopRuntime();
                inputTimer.Dispose();
                saveTimer.Dispose();
                walkTimer.Dispose();
                tray.Dispose();
            }
            base.Dispose(disposing);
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
        private readonly PokedexGrid grid = new PokedexGrid();
        private readonly CheckBox discoveredOnly = new CheckBox();
        private readonly TextBox nameSearch = new TextBox();
        private readonly Button clearSearch = new Button();
        private readonly Dictionary<string, string> searchNames = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Image[] themes = new Image[11];
        private readonly Rectangle minimizeBounds = new Rectangle(716, 22, 27, 27);
        private readonly Rectangle closeBounds = new Rectangle(749, 22, 27, 27);
        private int selectedGeneration;
        private string selectedRegion;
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
            string[] labels = { "전체\n도감", "1세대\n관동", "2세대\n성도", "3세대\n호연", "4세대\n신오", "5세대\n하나", "6세대\n칼로스", "7세대\n알로라", "8세대\n가라르", "9세대\n팔데아" };
            int lastGeneration = catalog.HasGen9 ? 9 : catalog.HasGen8 ? 8 : catalog.HasGen7 ? 7 : catalog.HasGen6 ? 6 : catalog.HasGen5 ? 5 : 4;
            for (int i = 0; i <= lastGeneration; i++)
            {
                if (catalog.Gen5Only && i != 5) continue;
                if (catalog.Gen5Only) selectedGeneration = 5;
                AddRegionButton(i, labels[i], i == 8 ? "galar" : null);
                if (i == 8) AddRegionButton(8, "8세대\n히스이", "hisui");
            }

            discoveredOnly.Name = "DiscoveredOnly";
            discoveredOnly.Text = "발견한 포켓몬만 보기";
            discoveredOnly.Location = new Point(19, 441);
            discoveredOnly.Size = new Size(160, 30);
            discoveredOnly.Font = new Font("Malgun Gothic", 8.5f, FontStyle.Bold);
            discoveredOnly.ForeColor = Color.FromArgb(248, 237, 225);
            discoveredOnly.BackColor = Color.FromArgb(109, 41, 53);
            discoveredOnly.FlatStyle = FlatStyle.Flat;
            discoveredOnly.CheckedChanged += delegate { ApplyFilters(); };
            Controls.Add(discoveredOnly);

            var searchLabel = new Label { Text = "이름 검색", Location = new Point(350, 87),
                Size = new Size(180, 19), ForeColor = Color.FromArgb(170, 193, 208),
                Font = new Font("Malgun Gothic", 8.5f, FontStyle.Bold) };
            Controls.Add(searchLabel);
            nameSearch.Name = "PokemonNameSearch";
            nameSearch.AccessibleName = "포켓몬 이름 검색";
            nameSearch.SetBounds(350, 108, 200, 25);
            nameSearch.Font = new Font("Malgun Gothic", 9f);
            nameSearch.BackColor = Color.FromArgb(24, 40, 54);
            nameSearch.ForeColor = Color.White;
            nameSearch.BorderStyle = BorderStyle.FixedSingle;
            nameSearch.MaxLength = 64;
            nameSearch.TextChanged += delegate { clearSearch.Enabled = nameSearch.TextLength > 0; ApplyFilters(); };
            Controls.Add(nameSearch);
            clearSearch.Name = "ClearPokemonSearch";
            clearSearch.AccessibleName = "이름 검색 지우기";
            clearSearch.Text = "×";
            clearSearch.SetBounds(554, 108, 26, 25);
            clearSearch.FlatStyle = FlatStyle.Flat;
            clearSearch.Font = new Font("Malgun Gothic", 9f, FontStyle.Bold);
            clearSearch.ForeColor = Color.FromArgb(234, 210, 201);
            clearSearch.Enabled = false;
            clearSearch.Click += delegate { nameSearch.Clear(); nameSearch.Focus(); };
            Controls.Add(clearSearch);

            grid.Location = new Point(190, 145);
            grid.Size = new Size(ClientSize.Width - 190, ClientSize.Height - 145);
            grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            grid.AutoScroll = true;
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

        private void AddRegionButton(int generation, string label, string region)
        {
            int index = regionButtons.Count;
            var button = new PokedexRegionButton(generation, label, region)
            {
                Location = new Point(19 + (index % 2) * 78, 183 + (index / 2) * 41),
                Size = new Size(74, 37), Selected = catalog.Gen5Only || generation == 0
            };
            button.Click += delegate { SelectRegion(generation, region); };
            regionButtons.Add(button);
            Controls.Add(button);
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
                if (NormalizeSearchName(nameSearch.Text).Length > 0)
                    g.DrawString("검색 " + grid.FilteredCount + "건", sub, muted, 593, 94);
            }
            using (var line = new Pen(Color.FromArgb(119, 144, 166), 2)) g.DrawLine(line, 210, 140, ClientSize.Width - 20, 140);
            using (var accent = new SolidBrush(Color.FromArgb(255, 227, 94))) g.FillRectangle(accent, 210, 139, 84, 3);
            DrawDexButton(g, minimizeBounds, "−", false);
            DrawDexButton(g, closeBounds, "×", true);
        }

        private void LoadPokemonCards()
        {
            foreach (PokemonSpecies species in catalog.AvailableSpecies)
            {
                var card = new PokedexCard(species.Key, species.Number, species.Name,
                    species.Generation, species.Types, themes[species.ThemeIndex], catalog.Sprite(species.Key, false),
                    catalog.Sprite(species.Key, false, true), selectPokemon, species.Region,
                    catalog.Sprite(species.Key, true), catalog.Sprite(species.Key, true, true))
                { Size = new Size(260, 109), Margin = new Padding(4, 4, 4, 8), Visible = false };
                cards.Add(card);
                searchNames.Add(species.Key, NormalizeSearchName(species.Name));
                grid.Controls.Add(card);
            }
        }

        private void LoadThemes()
        {
            string[] names = { null, "gen1-version-v2.png", "gen2-version-v2.png", "gen3-oras-v3.png", "gen4-version-v2.png", "gen5-black-white.png", "gen6-xy.png", "gen7-sun-moon.png", "gen8-sword-shield.png", "legends-arceus.png", "gen9-scarlet-violet.png" };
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

        private void DrawDexSidebar(Graphics g)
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
            int dividerY = 433;
            using (var line = new Pen(Color.FromArgb(178, 105, 105), 2)) g.DrawLine(line, 19, dividerY, 169, dividerY);
            using (var pad = new SolidBrush(Color.FromArgb(38, 30, 42)))
            {
                g.FillRectangle(pad, 29, 477, 14, 30);
                g.FillRectangle(pad, 20, 486, 32, 12);
            }
            using (var hint = new Font("Malgun Gothic", 7.5f))
            using (var brush = new SolidBrush(Color.FromArgb(234, 210, 201)))
                g.DrawString("등록한 포켓몬을 누르면\n다시 불러올 수 있어요", hint, brush, 63, 479);
        }

        private void SelectGeneration(int generation)
        {
            SelectRegion(generation, generation == 8 ? "galar" : null);
        }

        private void SelectRegion(int generation, string region)
        {
            selectedGeneration = generation;
            selectedRegion = region;
            foreach (var button in regionButtons)
                button.Selected = button.GenerationIndex == generation && button.RegionKey == region;
            ApplyFilters();
        }

        private static void DrawDexButton(Graphics graphics, Rectangle bounds, string text, bool danger)
        {
            using (var fill = new SolidBrush(Color.FromArgb(79, 38, 49))) graphics.FillRectangle(fill, bounds);
            using (var pen = new Pen(Color.FromArgb(216, 138, 123)))
                graphics.DrawRectangle(pen, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
            int centerX = bounds.X + bounds.Width / 2;
            int centerY = bounds.Y + bounds.Height / 2;
            var smoothing = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var glyph = new Pen(Color.White, 2f))
            {
                glyph.StartCap = LineCap.Square;
                glyph.EndCap = LineCap.Square;
                if (text == "×")
                {
                    graphics.DrawLine(glyph, centerX - 4, centerY - 4, centerX + 4, centerY + 4);
                    graphics.DrawLine(glyph, centerX + 4, centerY - 4, centerX - 4, centerY + 4);
                }
                else graphics.DrawLine(glyph, centerX - 4, centerY, centerX + 4, centerY);
            }
            graphics.SmoothingMode = smoothing;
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
            string query = NormalizeSearchName(nameSearch.Text);
            var generationKeys = new HashSet<string>(catalog.ForGeneration(selectedGeneration).Select(species => species.Key),
                StringComparer.OrdinalIgnoreCase);
            if (selectedRegion != null)
                generationKeys.IntersectWith(catalog.ForGeneration(selectedGeneration)
                    .Where(species => species.Region == selectedRegion).Select(species => species.Key));
            grid.SetCards(cards.Where(card => generationKeys.Contains(card.Key)
                && (!(discoveredOnly.Checked || query.Length > 0) || card.IsDiscovered)
                && (query.Length == 0 || searchNames[card.Key].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)));
            Invalidate(new Rectangle(590, 88, 190, 48));
        }

        private static string NormalizeSearchName(string name)
        {
            return string.Concat(name.Where(character => !char.IsWhiteSpace(character)));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F))
            { nameSearch.Focus(); nameSearch.SelectAll(); return true; }
            if (keyData == Keys.Escape && nameSearch.Focused && nameSearch.TextLength > 0)
            { nameSearch.Clear(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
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
        public readonly string RegionKey;
        private readonly string label;
        private bool selected;

        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }

        public PokedexRegionButton(int generationIndex, string label, string regionKey = null)
        {
            GenerationIndex = generationIndex;
            RegionKey = regionKey;
            this.label = label;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleName = label.Replace('\n', ' ');
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var background = new SolidBrush(selected ? Color.FromArgb(23, 49, 58) : Color.FromArgb(52, 43, 54))) g.FillRectangle(background, ClientRectangle);
            using (var border = new Pen(selected ? Color.FromArgb(240, 217, 147) : Color.FromArgb(198, 128, 117), 2)) g.DrawRectangle(border, 1, 1, Width - 3, Height - 3);
            if (selected) using (var gold = new SolidBrush(Color.FromArgb(255, 227, 94))) g.FillRectangle(gold, 3, 3, 4, Height - 6);
            using (var font = new Font("Malgun Gothic", 8f, FontStyle.Bold))
            using (var brush = new SolidBrush(Color.FromArgb(240, 232, 223)))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(label, font, brush, new RectangleF(8, 2, Width - 12, Height - 4), format);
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
                var fallback = new Rectangle(x, y + 3, 50, 15);
                using (var fill = new SolidBrush(badge.Fill)) graphics.FillRectangle(fill, fallback);
                using (var font = new Font("Malgun Gothic", 6.5f, FontStyle.Bold))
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
            using (var shadow = new SolidBrush(Color.FromArgb(88, 0, 0, 0))) graphics.FillEllipse(shadow, x + 2, y + 2, 20, 20);
            using (var stone = new LinearGradientBrush(new Rectangle(x, y, 22, 22), light, dark, 48f))
                graphics.FillEllipse(stone, x, y, 22, 22);
            using (var lens = new GraphicsPath())
            {
                lens.AddEllipse(x + 2, y + 2, 18, 18);
                var clip = graphics.Save();
                graphics.SetClip(lens);
                using (var ribbon = new Pen(Color.FromArgb(180, light), 4f))
                    graphics.DrawBezier(ribbon, x + 1, y + 17, x + 3, y + 6, x + 9, y + 1, x + 21, y + 6);
                using (var innerColor = new Pen(Color.FromArgb(145, 217, 242, 255), 2.5f))
                    graphics.DrawBezier(innerColor, x + 3, y + 22, x + 7, y + 14, x + 15, y + 12, x + 19, y + 2);
                using (var lowerRibbon = new Pen(Color.FromArgb(100, dark), 3f))
                    graphics.DrawBezier(lowerRibbon, x + 2, y + 15, x + 9, y + 10, x + 15, y + 17, x + 21, y + 15);
                using (var depth = new LinearGradientBrush(new Rectangle(x, y, 22, 22), Color.FromArgb(6, 255, 255, 255), Color.FromArgb(85, 5, 12, 23), 90f))
                    graphics.FillEllipse(depth, x + 2, y + 2, 18, 18);
                graphics.Restore(clip);
            }
            using (var rim = new Pen(Color.FromArgb(145, 228, 239, 246), 1f)) graphics.DrawEllipse(rim, x + 1, y + 1, 19, 19);
            graphics.DrawImage(icon, new Rectangle(x + 5, y + 5, 12, 12));
            using (var glint = new LinearGradientBrush(new Rectangle(x + 3, y + 2, 11, 6), Color.FromArgb(130, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                graphics.FillEllipse(glint, x + 3, y + 2, 11, 6);
            using (var reflection = new Pen(Color.FromArgb(72, 245, 252, 255), 1f)) graphics.DrawArc(reflection, x + 4, y + 5, 14, 14, 35, 55);
            graphics.SmoothingMode = smoothing;
            graphics.InterpolationMode = interpolation;
            using (var font = new Font("Malgun Gothic", 7f, FontStyle.Bold))
            using (var brush = new SolidBrush(Color.FromArgb(237, 244, 247)))
                graphics.DrawString(badge.Name, font, brush, x + 26, y + 3);
        }
    }

    internal sealed class PokedexGrid : Panel
    {
        private PokedexCard[] filtered = new PokedexCard[0];
        private PokedexCard[] visibleCards = new PokedexCard[0];
        private bool arranging;
        private int scrolling;

        public PokedexGrid()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                // Buffer the card and its star together while the native scrollbar moves children.
                parameters.ExStyle |= 0x02000000; // WS_EX_COMPOSITED
                return parameters;
            }
        }

        protected override void WndProc(ref Message message)
        {
            bool scrollMessage = message.Msg == 0x115 || message.Msg == 0x114 || message.Msg == 0x20A;
            if (!scrollMessage) { base.WndProc(ref message); return; }
            scrolling++;
            try { base.WndProc(ref message); }
            finally
            {
                scrolling--;
                if (scrolling == 0) { ArrangeCards(); Invalidate(true); }
            }
        }
        public int FilteredCount { get { return filtered.Length; } }
        internal int VisibleCardCount { get { return visibleCards.Length; } }
        public new Point AutoScrollPosition
        {
            get { return base.AutoScrollPosition; }
            set { base.AutoScrollPosition = value; ArrangeCards(); }
        }

        public void SetCards(IEnumerable<PokedexCard> cards)
        {
            filtered = cards.ToArray();
            // Reset the logical viewport even before WinForms creates all child controls.
            SetDisplayRectLocation(0, 0);
            base.AutoScrollPosition = Point.Empty;
            if (scrolling == 0) ArrangeCards();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (filtered.Length != 0) return;
            using (var font = new Font("Malgun Gothic", 11f))
            using (var brush = new SolidBrush(Color.FromArgb(170, 193, 208)))
                e.Graphics.DrawString("조건에 맞는 포켓몬이 없어요.", font, brush, 24, 28);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (scrolling == 0) ArrangeCards();
        }

        protected override void OnScroll(ScrollEventArgs e)
        {
            base.OnScroll(e);
            // OnScroll runs before WinForms has committed its new display rectangle.
            if (scrolling == 0) ArrangeCards();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            // WinForms moves child controls after raising Scroll. Reposition the
            // virtualized cards once the wheel operation has finished.
            if (scrolling == 0) ArrangeCards();
        }

        private void ArrangeCards()
        {
            if (arranging || IsDisposed) return;
            arranging = true;
            try
            {
                int columns = Math.Max(1, (ClientSize.Width - Padding.Horizontal) / 268);
                int height = Padding.Vertical + ((filtered.Length + columns - 1) / columns) * 121;
                if (AutoScrollMinSize.Height != height) AutoScrollMinSize = new Size(0, height);
                // Scrollbar visibility may have changed the available width.
                columns = Math.Max(1, (ClientSize.Width - Padding.Horizontal) / 268);
                height = Padding.Vertical + ((filtered.Length + columns - 1) / columns) * 121;
                if (AutoScrollMinSize.Height != height) AutoScrollMinSize = new Size(0, height);
                int scrollY = -base.AutoScrollPosition.Y;
                int rowCount = (filtered.Length + columns - 1) / columns;
                int firstRow = Math.Max(0, scrollY / 121 - 1);
                int lastRow = Math.Min(rowCount - 1, (scrollY + ClientSize.Height) / 121 + 1);
                var visible = new List<PokedexCard>();
                var visibleIndices = new List<int>();
                for (int row = firstRow; row <= lastRow; row++)
                {
                    int y = Padding.Top + 4 + row * 121 - scrollY;
                    if (y + 109 <= 0 || y >= ClientSize.Height) continue;
                    for (int column = 0; column < columns; column++)
                    {
                        int index = row * columns + column;
                        if (index >= filtered.Length) break;
                        visible.Add(filtered[index]);
                        visibleIndices.Add(index);
                    }
                }
                SuspendLayout();
                try
                {
                    foreach (PokedexCard card in visibleCards)
                        if (!visible.Contains(card))
                        {
                            card.Visible = false;
                            card.Location = Point.Empty;
                        }
                    for (int i = 0; i < visible.Count; i++)
                    {
                        PokedexCard card = visible[i];
                        int index = visibleIndices[i];
                        int y = Padding.Top + 4 + (index / columns) * 121 - scrollY;
                        var bounds = new Rectangle(Padding.Left + 4 + (index % columns) * 268, y, 260, 109);
                        if (card.Bounds != bounds) card.Bounds = bounds;
                        if (!card.Visible) card.Visible = true;
                    }
                    visibleCards = visible.ToArray();
                }
                finally { ResumeLayout(false); }
            }
            finally { arranging = false; }
        }
    }

    internal sealed class PokedexShinyButton : Button
    {
        public PokedexShinyButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            using (var border = new Pen(FlatAppearance.BorderColor))
                g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = (Width - 1) / 2f, cy = (Height - 1) / 2f;
            float radius = Math.Min(Width, Height) * .31f;
            var points = new PointF[10];
            for (int i = 0; i < points.Length; i++)
            {
                double angle = -Math.PI / 2 + i * Math.PI / 5;
                float r = i % 2 == 0 ? radius : radius * .44f;
                points[i] = new PointF(cx + (float)Math.Cos(angle) * r, cy + (float)Math.Sin(angle) * r);
            }
            using (var fill = new SolidBrush(ForeColor)) g.FillPolygon(fill, points);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, new Rectangle(3, 3, Width - 6, Height - 6));
        }
    }

    internal sealed class PokedexCard : Control
    {
        private static readonly string[] regionNames = { "", "관동", "성도", "호연", "신오", "하나", "칼로스", "알로라", "가라르/히스이", "팔데아" };
        public readonly string Key;
        private readonly int number;
        private readonly string pokemonName;
        private readonly int generation;
        private readonly string regionLabel;
        private readonly string[] types;
        private readonly Image theme;
        private readonly string imagePath;
        private readonly string shinyImagePath;
        private readonly string walkImagePath;
        private readonly string shinyWalkImagePath;
        private readonly Action<string, bool> selectPokemon;
        private readonly Button shinyToggle = new PokedexShinyButton();
        private readonly EventHandler spriteFrameChanged;
        private Image sprite;
        private bool animating;
        private int frameInvalidateQueued;
        private bool discovered;
        private bool shiny;
        private bool showingShiny;
        private bool initialized;

        public bool IsDiscovered { get { return discovered; } }
        public bool IsShiny { get { return shiny; } }
        public bool IsShowingShiny { get { return showingShiny; } }
        internal bool HasLoadedSprite { get { return sprite != null; } }
        internal bool IsAnimating { get { return animating; } }

        public PokedexCard(string key, int number, string pokemonName, int generation, string[] types, Image theme,
            string imagePath, string shinyImagePath, Action<string, bool> selectPokemon, string region = null,
            string walkImagePath = null, string shinyWalkImagePath = null)
        {
            Key = key;
            this.number = number;
            this.pokemonName = pokemonName;
            this.generation = generation;
            regionLabel = region == "hisui" ? "히스이" : region == "galar" ? "가라르" : regionNames[generation];
            this.types = types;
            this.theme = theme;
            this.imagePath = imagePath;
            this.shinyImagePath = shinyImagePath;
            this.walkImagePath = walkImagePath;
            this.shinyWalkImagePath = shinyWalkImagePath;
            this.selectPokemon = selectPokemon;
            spriteFrameChanged = OnSpriteFrameChanged;
            DoubleBuffered = true;
            AccessibleName = "도감 번호 " + number + " 미발견";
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
            if (wasDiscovered != discovered || previousPreview != showingShiny) LoadSprite();
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!initialized) return;
            if (!Visible) StopSpriteAnimation();
            else if (discovered && sprite == null) LoadSprite();
            else StartSpriteAnimation();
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
            StopSpriteAnimation();
            if (sprite != null)
            {
                sprite.Dispose();
                sprite = null;
            }
            string path = showingShiny ? shinyImagePath : imagePath;
            if (discovered && Visible && File.Exists(path))
            {
                sprite = Image.FromFile(path);
                string walkPath = showingShiny ? shinyWalkImagePath : walkImagePath;
                if (!ImageAnimator.CanAnimate(sprite) && !string.Equals(path, walkPath, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(walkPath))
                {
                    var walk = Image.FromFile(walkPath);
                    if (ImageAnimator.CanAnimate(walk))
                    {
                        sprite.Dispose();
                        sprite = walk;
                    }
                    else walk.Dispose();
                }
                StartSpriteAnimation();
            }
        }

        private void StartSpriteAnimation()
        {
            if (animating || sprite == null || !Visible || !ImageAnimator.CanAnimate(sprite)) return;
            ImageAnimator.Animate(sprite, spriteFrameChanged);
            animating = true;
        }

        private void StopSpriteAnimation()
        {
            if (!animating) return;
            ImageAnimator.StopAnimate(sprite, spriteFrameChanged);
            animating = false;
        }

        private void OnSpriteFrameChanged(object sender, EventArgs e)
        {
            if (!Visible || IsDisposed || !IsHandleCreated || Interlocked.Exchange(ref frameInvalidateQueued, 1) != 0) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    Interlocked.Exchange(ref frameInvalidateQueued, 0);
                    if (!IsDisposed && Visible) Invalidate();
                }));
            }
            catch (InvalidOperationException) { Interlocked.Exchange(ref frameInvalidateQueued, 0); }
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
            if (discovered && sprite == null) LoadSprite();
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
            using (var muted = new SolidBrush(Color.FromArgb(180, 198, 211))) e.Graphics.DrawString("No." + number.ToString("000") + " · " + regionLabel, numFont, muted, 88, 16);
            if (discovered && sprite != null)
            {
                ImageAnimator.UpdateFrames(sprite);
                Rectangle source = PokemonNameLayout.SpriteViewport(Key);
                if (source.IsEmpty) source = new Rectangle(0, 0, sprite.Width, sprite.Height);
                int spriteArea = Key.IndexOf("totem", StringComparison.OrdinalIgnoreCase) >= 0 ? 70 : 64;
                float scale = Math.Min(spriteArea / (float)source.Width, spriteArea / (float)source.Height);
                int width = (int)Math.Round(source.Width * scale), height = (int)Math.Round(source.Height * scale);
                e.Graphics.DrawImage(sprite, new Rectangle(9 + (70 - width) / 2, 27 + (70 - height) / 2, width, height), source, GraphicsUnit.Pixel);
            }
            else
            {
                using (var lockFont = new Font("Consolas", 28, FontStyle.Bold))
                using (var lockBrush = new SolidBrush(Color.FromArgb(85, 101, 119))) e.Graphics.DrawString("?", lockFont, lockBrush, 30, 41);
            }
            string[] nameLines = PokemonNameLayout.Split(pokemonName);
            nameLines[1] = PokemonNameLayout.DisplayForm(nameLines[1]);
            bool hasForm = discovered && nameLines[1].Length > 0;
            using (var nameFont = new Font("Malgun Gothic", 10f, FontStyle.Bold))
            using (var formFont = new Font("Malgun Gothic", PokemonNameLayout.FittedFontSize(e.Graphics, nameLines[1], 7.5f, 5.5f, Width - 102), FontStyle.Bold))
            using (var nameBrush = new SolidBrush(showingShiny ? Color.FromArgb(255, 219, 93) : discovered ? Color.White : Color.FromArgb(82, 94, 119)))
            using (var nameFormat = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            {
                e.Graphics.DrawString(discovered ? nameLines[0] : "미발견", nameFont, nameBrush,
                    new RectangleF(88, hasForm ? 32 : 39, Width - 102, 22), nameFormat);
                if (hasForm) e.Graphics.DrawString(nameLines[1], formFont, nameBrush, new RectangleF(88, 51, Width - 102, 14), nameFormat);
            }
            if (discovered)
                for (int i = 0; i < types.Length; i++) PokemonTypeDisplay.DrawBadge(e.Graphics, types[i], 88 + i * 70, hasForm ? 66 : 60);
            using (var stageFont = new Font("Malgun Gothic", 7.5f, FontStyle.Bold))
            using (var stageBrush = new SolidBrush(discovered ? Color.FromArgb(255, 213, 69) : Color.FromArgb(66, 76, 98)))
                e.Graphics.DrawString(shiny ? (showingShiny ? "이로치 모습" : "일반 모습") : discovered ? "등록 완료" : "미등록", stageFont, stageBrush, 89, hasForm ? 92 : 89);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && sprite != null) { StopSpriteAnimation(); sprite.Dispose(); sprite = null; }
            base.Dispose(disposing);
        }
    }
}
