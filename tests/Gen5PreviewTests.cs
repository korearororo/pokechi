using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class Gen5PreviewTests
    {
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        private static void Check(bool value, string message) { if (!value) { Console.WriteLine("FAIL: " + message); throw new Exception(message); } }

        [STAThread]
        private static int Main()
        {
            string root = Directory.GetCurrentDirectory();
            var oldCatalog = new PokemonCatalog(root, false);
            var catalog = new PokemonCatalog(root);
            string builtRoot = Path.Combine(root, "dist");
            if (Directory.Exists(Path.Combine(builtRoot, "assets")))
                Check(new PokemonCatalog(builtRoot).Species.Count == 1353, "Built app cannot locate Gen5-Gen9 sprites");
            Check(!oldCatalog.HasGen5 && oldCatalog.Species.Count == 554, "Legacy catalog changed");
            Check(catalog.HasGen5 && catalog.HasGen6 && catalog.HasGen7 && catalog.Species.Count == 1353, "Gen5-Gen9 forms are missing");
            Check(catalog.Species.Select(item => item.Number).Distinct().Count() == 1025, "National Dex count");
            Check(catalog.Species.Count(item => item.Generation == 5) == 176, "Gen5 form count");
            Check(catalog.Species.Select(item => item.Name).Distinct().Count() == 1353, "Korean form names must be unique");
            Check(catalog.Get("snivy").Name == "주리비얀" && catalog.Get("tornadus_therian").Name.Contains("영물폼"),
                "Representative Korean names");
            Check(catalog.Get("kyurem_black").IsRare && catalog.Get("genesect_chill").IsRare, "Rare form classification");
            var rareGen5 = catalog.Species.Where(item => item.Generation == 5 && item.IsRare).ToArray();
            Check(rareGen5.Select(item => item.Number).Distinct().Count() == 13, "Gen5 rare species count");
            foreach (var item in rareGen5)
            {
                Color body, signature;
                Check(LegendaryFrameRenderer.TryGetColors(item, out body, out signature) &&
                      body != Color.Empty && signature != Color.Empty, "Missing Gen5 palette: " + item.Key);
                using (var frame = new Bitmap(260, 84))
                using (var graphics = Graphics.FromImage(frame))
                    Check(LegendaryFrameRenderer.TryDraw(graphics, new Rectangle(5, 5, 248, 74), item) &&
                          frame.GetPixel(6, 40).A > 0 && frame.GetPixel(80, 42).A == 0,
                          "Missing Gen5 frame: " + item.Key);
                using (var effect = new Bitmap(260, 142))
                using (var graphics = Graphics.FromImage(effect))
                {
                    graphics.Clear(Color.Fuchsia);
                    new LegendaryEntranceParticles(item, DateTime.UtcNow.AddMilliseconds(-600))
                        .Draw(graphics, new Point(130, 109), DateTime.UtcNow, false);
                    Check(Enumerable.Range(82, 58).Any(y => Enumerable.Range(0, 260)
                        .Any(x => effect.GetPixel(x, y).ToArgb() != Color.Fuchsia.ToArgb())),
                        "Missing Gen5 particles: " + item.Key);
                }
            }
            Color victiniBody, victiniSignature;
            LegendaryFrameRenderer.TryGetColors(catalog.Get("victini"), out victiniBody, out victiniSignature);
            Check(victiniBody.ToArgb() == Color.FromArgb(0xEC, 0xA7, 0x65).ToArgb(), "Gen5 palette board not applied");
            Check(UpdateNoticeWindow.SummaryText.Contains("1~7세대") &&
                  UpdateNoticeWindow.SummaryText.Contains("자동 리롤") &&
                  UpdateNoticeWindow.SummaryText.Contains("전설·환상") &&
                  UpdateNoticeWindow.SummaryText.Contains("Google 계정") &&
                  UpdateNoticeWindow.SummaryText.Contains("90%") &&
                  UpdateNoticeWindow.SummaryText.Contains("4.5%") &&
                  UpdateNoticeWindow.SummaryText.Contains("계정 연동 선물") &&
                  UpdateNoticeWindow.SummaryText.Contains("이로치 3마리") &&
                  UpdateNoticeWindow.SummaryText.Contains("이 PC에서"),
                  "Update notice must match the current release and local account reward");
            string noticeFolder = Path.Combine(Path.GetTempPath(), "pokechi-notice-" + Guid.NewGuid().ToString("N"));
            string noticeStatePath = Path.Combine(noticeFolder, "state.txt");
            try
            {
                Check(UpdateNoticePreferences.ShouldShow(noticeStatePath), "Current notice should appear before dismissal");
                using (var notice = new UpdateNoticeWindow(noticeStatePath))
                {
                    var optOut = notice.Controls.OfType<CheckBox>().Single();
                    Check(optOut.Text == "다시 열지 않기", "Notice opt-out missing");
                    Check(!notice.Controls.OfType<Label>().Any(label => label.Text.Contains("외부 공유 권리")),
                        "The clipped Gen5 footer must not appear in the notice");
                    optOut.Checked = true;
                    typeof(UpdateNoticeWindow).GetMethod("OnFormClosing", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(notice, new object[] { new FormClosingEventArgs(CloseReason.UserClosing, false) });
                }
                Check(!UpdateNoticePreferences.ShouldShow(noticeStatePath) && File.Exists(UpdateNoticePreferences.MarkerPath(noticeStatePath)),
                    "3.0 notice dismissal must persist");
                var rewardState = PetState.Load(noticeStatePath, catalog);
                var rewardKeys = UpdateRewardManager.PickThree(catalog, rewardState);
                Check(rewardKeys.Length == 3 && rewardKeys.Select(key => catalog.Get(key).Number).Distinct().Count() == 3,
                    "An account reward must offer three distinct Pokemon");
                Check(UpdateRewardManager.Apply(rewardState, rewardKeys, catalog) &&
                    rewardKeys.All(key => rewardState.ShinyKeys.Contains(key) && rewardState.DiscoveredKeys.Contains(key)),
                    "Account reward must register shiny and normal entries together");
                Check(!UpdateRewardManager.Apply(rewardState, rewardKeys, catalog), "Reapplying the same claim must be idempotent");
                rewardState.Save(noticeStatePath);
                Check(rewardKeys.All(key => PetState.Load(noticeStatePath, catalog).ShinyKeys.Contains(key)),
                    "Account reward must survive a save/reload");
                using (var rewardWindow = new UpdateRewardWindow(catalog, new UpdateRewardReceipt { Keys = rewardKeys }))
                {
                    rewardWindow.Show();
                    Application.DoEvents();
                    Directory.CreateDirectory("diagnostics");
                    using (var unopened = new Bitmap(rewardWindow.Width, rewardWindow.Height))
                    {
                        rewardWindow.DrawToBitmap(unopened, new Rectangle(Point.Empty, unopened.Size));
                        unopened.Save(Path.Combine("diagnostics", "update-reward-unopened.png"));
                    }
                    for (int i = 0; i < 3; i++) rewardWindow.RevealNext();
                    Check(rewardWindow.AllRevealed, "The reward window must reveal all three shiny Pokemon");
                    using (var preview = new Bitmap(rewardWindow.Width, rewardWindow.Height))
                    {
                        rewardWindow.DrawToBitmap(preview, new Rectangle(Point.Empty, preview.Size));
                        preview.Save(Path.Combine("diagnostics", "update-reward-preview.png"));
                    }
                    rewardWindow.Hide();
                }
                string completeFolder = Path.Combine(noticeFolder, "complete-dex");
                string completePath = Path.Combine(completeFolder, "state.txt");
                var completeState = PetState.Load(completePath, catalog);
                completeState.ShinyKeys.UnionWith(catalog.AvailableSpecies.Select(item => item.Key));
                completeState.DiscoveredKeys.UnionWith(completeState.ShinyKeys);
                var completeKeys = UpdateRewardManager.PickThree(catalog, completeState);
                Check(completeKeys.Length == 3 && completeKeys.Select(key => catalog.Get(key).Number).Distinct().Count() == 3,
                    "A completed shiny dex must settle the one-time claim without repeating a species");
            }
            finally { if (Directory.Exists(noticeFolder)) Directory.Delete(noticeFolder, true); }
            foreach (var item in catalog.Species.Where(item => item.Generation == 5))
            {
                Check(item.Tier >= 0 && item.Tier <= 2, "Missing evolution tier: " + item.Key);
                foreach (bool shiny in new[] { false, true })
                    foreach (bool walking in new[] { false, true })
                    {
                        string sprite = catalog.Sprite(item.Key, walking, shiny);
                        Check(File.Exists(sprite), "Missing sprite: " + item.Key);
                        using (var image = Image.FromFile(sprite))
                            Check(image.Width > 0 && image.Height > 0, "Unreadable sprite: " + item.Key);
                    }
            }
            Check(catalog.PickPath("deerling_summer", null).Keys.Contains("sawsbuck_summer"), "Seasonal evolution mismatch");
            Check(catalog.PickPath("frillish_female", null).Keys.Contains("jellicent_female"), "Female evolution mismatch");
            var discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int lastTier = 0;
            for (int i = 0; i < catalog.Species.Count; i++)
            {
                var drawn = catalog.Draw(discovered);
                Check(drawn != null && drawn.Tier >= lastTier && discovered.Add(drawn.Key), "Draw order or duplicate");
                lastTier = drawn.Tier;
            }
            Check(catalog.Draw(discovered) == null, "Complete dex should stop drawing");
            var shinyDiscovered = new HashSet<string>(catalog.Species.Select(item => item.Key), StringComparer.OrdinalIgnoreCase);
            shinyDiscovered.Remove("oshawott");
            bool shinyResult;
            var secondOshawott = catalog.Draw(discovered, shinyDiscovered, out shinyResult);
            Check(secondOshawott != null && secondOshawott.Key == "oshawott" && shinyResult,
                "A previously discovered normal Oshawott must remain obtainable as shiny");
            shinyDiscovered.Add("oshawott");
            Check(catalog.Draw(discovered, shinyDiscovered, out shinyResult) == null,
                "A fully collected normal/shiny Gen5 catalog must be exhausted");
            string statePath = Path.Combine(Path.GetTempPath(), "pokechi-gen5-preview-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                var state = new PetState { ActiveKey = "snivy", HatchKey = "snivy", ActivePath = catalog.PickPath("snivy", null).Id };
                state.DiscoveredKeys.Add("snivy");
                state.ShinyKeys.Add("snivy");
                state.Save(statePath);
                var restored = PetState.Load(statePath, catalog);
                Check(restored.ActiveKey == "snivy" && restored.DiscoveredKeys.Contains("snivy") &&
                    restored.ShinyKeys.Contains("snivy"), "Gen5 save roundtrip");
                using (var dex = new PokedexWindow(catalog, restored, null))
                {
                    var regions = dex.Controls.OfType<PokedexRegionButton>().OrderBy(button => button.GenerationIndex).ToArray();
                    Check(regions.Select(button => button.GenerationIndex).SequenceEqual(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 8, 9 }) &&
                          regions.Count(button => button.RegionKey == "hisui") == 1 && regions.Count(button => button.RegionKey == "galar") == 1,
                          "Expected All, Gen1-Gen9, and distinct Galar/Hisui filters");
                    Check(dex.Controls.OfType<PokedexRegionButton>().Max(button => button.Bottom) <
                          dex.Controls.OfType<CheckBox>().Single().Top, "Gen5 sidebar controls overlap");
                    var grid = dex.Controls.OfType<PokedexGrid>().Single();
                    Check(grid.Controls.Count == 1353, "Dex cards missing");
                    foreach (var region in regions)
                    {
                        typeof(PokedexWindow).GetMethod("SelectRegion", BindingFlags.NonPublic | BindingFlags.Instance)
                            .Invoke(dex, new object[] { region.GenerationIndex, region.RegionKey });
                        Check(region.Selected && regions.Count(button => button.Selected) == 1 &&
                              grid.FilteredCount == catalog.ForGeneration(region.GenerationIndex)
                                  .Count(species => region.RegionKey == null || species.Region == region.RegionKey),
                              "Region selection/card count mismatch: " + region.GenerationIndex);
                    }
                    typeof(PokedexWindow).GetMethod("SelectGeneration", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(dex, new object[] { 5 });
                    Check(dex.Controls.OfType<PokedexRegionButton>().Single(button => button.GenerationIndex == 5).Selected &&
                          grid.Controls.OfType<PokedexCard>().Count(card => catalog.Get(card.Key).Generation == 5) == 176,
                          "Gen5 filter selection or card count");
                }
                restored.ActiveKey = "pikachu";
                restored.ActivePath = catalog.PickPath("pikachu", null).Id;
                restored.Save(statePath);
                Check(PetState.Load(statePath, catalog).DiscoveredKeys.Contains("snivy"), "Gen5 discovery must survive saving another Pokemon");
                var lateState = new PetState();
                foreach (var item in catalog.Species.Where(item => item.Generation == 5))
                { lateState.DiscoveredKeys.Add(item.Key); lateState.ShinyKeys.Add(item.Key); }
                using (var dex = new PokedexWindow(catalog, lateState, null))
                {
                    dex.StartPosition = FormStartPosition.Manual;
                    dex.Location = new Point(10000, 100);
                    dex.Show();
                    Application.DoEvents();
                    var grid = dex.Controls.OfType<PokedexGrid>().Single();
                    var cards = grid.Controls.OfType<PokedexCard>().ToArray();
                    Check(cards.Count(card => card.Visible) <= 8 && cards.Count(card => card.IsAnimating) <= cards.Count(card => card.Visible),
                        "Offscreen Pokedex GIFs should not animate");
                    Check(cards.Count(card => card.HasLoadedSprite) <= cards.Count(card => card.Visible),
                        "Pokedex should load only initially visible sprites");
                    var wheel = typeof(PokedexGrid).GetMethod("OnMouseWheel", BindingFlags.NonPublic | BindingFlags.Instance);
                    for (int step = 0; step < 4; step++)
                    {
                        wheel.Invoke(grid, new object[] { new MouseEventArgs(MouseButtons.None, 0, 20, 20, -120) });
                        Application.DoEvents();
                        Check(cards.Any(card => card.Visible && card.Bottom > 0 && card.Top < grid.ClientSize.Height),
                            "Mouse wheel left the catalog viewport blank");
                    }
                    SendMessage(grid.Handle, 0x115, new IntPtr(1), IntPtr.Zero);
                    Application.DoEvents();
                    Check(cards.Any(card => card.Visible && card.Bottom > 0 && card.Top < grid.ClientSize.Height),
                        "Scrollbar left the catalog viewport blank");
                    for (int i = 0; i < cards.Length; i++)
                    {
                        if (catalog.Get(cards[i].Key).Generation != 5) continue;
                        grid.AutoScrollPosition = new Point(0, (i / 2) * 121);
                        Application.DoEvents();
                        var card = cards[i];
                        var star = card.Controls.OfType<Button>().Single();
                        Check(card.Visible && card.Bottom > 0 && card.Top < grid.ClientSize.Height,
                            "Late catalog card unreachable: " + card.Key);
                        Check(card.HasLoadedSprite, "Visible discovered card should load: " + card.Key);
                        if (card.Key == "victini") Check(card.IsAnimating, "Animated visible card should run its GIF");
                        Check(star.Visible && card.ClientRectangle.Contains(star.Bounds) &&
                            star.PointToScreen(Point.Empty).Y - card.PointToScreen(Point.Empty).Y == 6,
                            "Shiny toggle escaped late card: " + card.Key);
                        Check(cards.Count(item => item.Visible) <= 8 && cards.Where(item => item.IsAnimating).All(item => item.Visible),
                            "Offscreen Pokedex GIF kept animating after scroll");
                    }
                    dex.Controls.OfType<CheckBox>().Single().Checked = true;
                    Application.DoEvents();
                    Check(grid.FilteredCount == 176 && cards.Single(c => c.Key == "victini").Visible,
                        "Filtering after scrolling must return to first Gen5 card");
                    Check(cards.Where(c => c.Visible).All(c => c.Controls.OfType<Button>().Single().Top == 6),
                        "Filtering must not corrupt child button coordinates");
                    dex.Close();
                }
                var oldState = new PetState { ActiveKey = "pikachu", HatchKey = "pikachu", ActivePath = oldCatalog.PickPath("pikachu", null).Id };
                oldState.DiscoveredKeys.Add("bulbasaur");
                oldState.Save(statePath);
                Check(PetState.Load(statePath, catalog).DiscoveredKeys.Contains("bulbasaur"), "Old save must load in Gen5 preview");
            }
            finally { if (File.Exists(statePath)) File.Delete(statePath); }
            Console.WriteLine("Gen5 app catalog, sprites, draw, dex, and save: OK");
            return 0;
        }
    }
}
