using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class PokedexSearchTests
    {
        static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static int checks;
        static void Check(bool ok, string reason) { checks++; if (!ok) throw new Exception(reason); }
        static void Generation(PokedexWindow dex, int generation)
        { typeof(PokedexWindow).GetMethod("SelectGeneration", Private).Invoke(dex, new object[] { generation }); }
        static void Capture(PokedexWindow dex, string name)
        {
            if (!dex.Visible) dex.Show();
            Application.DoEvents();
            using (var bitmap = new Bitmap(dex.Width, dex.Height))
            { dex.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size)); bitmap.Save("diagnostics/dex-search/" + name + ".png"); }
        }
        [STAThread] static int Main(string[] args)
        {
            try
            {
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                var catalog = new PokemonCatalog(Directory.GetCurrentDirectory());
                var state = new PetState();
                state.DiscoveredKeys.Add("raichu"); state.ShinyKeys.Add("raichu");
                string selected = null; bool selectedShiny = false;
                Directory.CreateDirectory("diagnostics/dex-search");
                using (var dex = new PokedexWindow(catalog, state, (key, shiny) => { selected = key; selectedShiny = shiny; }))
                {
                    var search = dex.Controls.OfType<TextBox>().Single();
                    var clear = dex.Controls.OfType<Button>().Single(b => b.Name == "ClearPokemonSearch");
                    var discovered = dex.Controls.OfType<CheckBox>().Single();
                    var grid = dex.Controls.OfType<PokedexGrid>().Single();
                    Check(grid.FilteredCount == 1353 && !clear.Enabled, "Initial full catalog");
                    Check(search.Bottom < grid.Top && clear.Right < 590, "Search overlaps grid or collection count");
                    Check(search.AccessibleName == "포켓몬 이름 검색", "Search accessibility label");
                    search.Text = "라이츄";
                    Check(grid.FilteredCount == 2 && clear.Enabled, "Base and Alolan partial-name search");
                    Capture(dex, "name-and-regional-form");
                    search.Text = " 라 이 츄 ";
                    Check(grid.FilteredCount == 2, "Whitespace-insensitive name search");
                    Generation(dex, 7);
                    Check(grid.FilteredCount == 1, "Gen7 + name must include only Alolan form");
                    discovered.Checked = true;
                    Check(grid.FilteredCount == 0, "Undiscovered regional form must stay hidden");
                    Capture(dex, "no-results");
                    Generation(dex, 1);
                    Check(grid.FilteredCount == 1, "Generation + discovered + search intersection");
                    var card = grid.Controls.OfType<PokedexCard>().Single(c => c.Key == "raichu");
                    typeof(PokedexCard).GetMethod("ToggleShinyPreview", Private).Invoke(card, null);
                    typeof(PokedexCard).GetMethod("OnMouseClick", Private).Invoke(card, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 120, 45, 0) });
                    Check(selected == "raichu" && selectedShiny, "Search result shiny selection callback");
                    search.Text = "__no_such_name__";
                    Check(grid.FilteredCount == 0, "Unknown query");
                    typeof(Button).GetMethod("OnClick", Private).Invoke(clear, new object[] { EventArgs.Empty });
                    Check(!clear.Enabled && grid.FilteredCount == 1, "Clearing retains other filters");
                    var command = typeof(PokedexWindow).GetMethod("ProcessCmdKey", Private);
                    Check((bool)command.Invoke(dex, new object[] { Message.Create(dex.Handle, 0, IntPtr.Zero, IntPtr.Zero), Keys.Control | Keys.F }) && search.Focused, "Ctrl+F search focus");
                    search.Text = "test";
                    Check((bool)command.Invoke(dex, new object[] { Message.Create(dex.Handle, 0, IntPtr.Zero, IntPtr.Zero), Keys.Escape }) && search.TextLength == 0, "Escape clears search");
                    discovered.Checked = false; Generation(dex, 0);
                    grid.AutoScrollPosition = new Point(0, 3000);
                    search.Text = "로토무";
                    Check(grid.FilteredCount == 6 && grid.AutoScrollPosition.Y == 0, "Searching resets old scroll offset");
                    search.Text = "팔데아";
                    Check(grid.FilteredCount == 4, "Form label search");
                    Capture(dex, "form-name");
                    search.Text = "나오하"; Generation(dex, 9);
                    Check(grid.FilteredCount == 1, "Gen9 name query");
                    Capture(dex, "gen9");
                    search.Text = "   ";
                    Check(grid.FilteredCount == 139, "Whitespace-only restores current generation");
                    Generation(dex, 0); search.Clear();
                    Check(grid.FilteredCount == 1353, "Full catalog restoration");
                    Check(state.DiscoveredKeys.SetEquals(new[] { "raichu" }) && state.ShinyKeys.SetEquals(new[] { "raichu" }), "Search changed collection");
                }
                Console.WriteLine("PASS Pokedex search: " + checks + " checks; partial/form names, combined filters, empty/clear, scroll reset, shiny selection. Isolated in-memory state; no user files/network/hooks.");
                if (args.Contains("--preview"))
                {
                    var preview = new PetState();
                    preview.DiscoveredKeys.UnionWith(catalog.Species.Select(s => s.Key));
                    preview.ShinyKeys.UnionWith(catalog.Species.Select(s => s.Key));
                    Application.Run(new PokedexWindow(catalog, preview, null));
                }
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        }
    }
}
