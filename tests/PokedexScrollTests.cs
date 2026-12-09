using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class PokedexScrollTests
    {
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
        static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static int checks;
        static bool headless;
        static void Verify(PokedexGrid grid, string context)
        {
            var filtered = (PokedexCard[])typeof(PokedexGrid).GetField("filtered", Private).GetValue(grid);
            var visible = headless
                ? (PokedexCard[])typeof(PokedexGrid).GetField("visibleCards", Private).GetValue(grid)
                : grid.Controls.OfType<PokedexCard>().Where(c => c.Visible).ToArray();
            int columns = Math.Max(1, (grid.ClientSize.Width - grid.Padding.Horizontal) / 268);
            int scroll = -grid.AutoScrollPosition.Y;
            if (visible.Length == 0) throw new Exception(context + ": blank viewport");
            foreach (var card in visible)
            {
                int index = Array.IndexOf(filtered, card);
                int expectedY = grid.Padding.Top + 4 + index / columns * 121 - scroll;
                int expectedX = grid.Padding.Left + 4 + index % columns * 268;
                checks++;
                if (card.Top != expectedY || card.Left != expectedX)
                    throw new Exception(context + ": " + card.Key + " drift actual=" + card.Location + " expected=" + expectedX + "," + expectedY + " scroll=" + scroll);
                if (card.Controls.OfType<Button>().Single().Location != new Point(229, 6))
                    throw new Exception(context + ": nested star moved");
            }
        }

        [STAThread] static int Main(string[] args)
        {
            try
            {
                headless = args.Contains("--headless");
                Application.EnableVisualStyles();
                var catalog = new PokemonCatalog(Directory.GetCurrentDirectory());
                var state = new PetState();
                state.DiscoveredKeys.UnionWith(catalog.Species.Select(s => s.Key));
                state.ShinyKeys.UnionWith(state.DiscoveredKeys);
                using (var dex = new PokedexWindow(catalog, state, null))
                {
                    dex.StartPosition = FormStartPosition.Manual;
                    dex.Location = new Point(10000, 100);
                    if (!headless) { dex.Show(); Application.DoEvents(); }
                    var grid = dex.Controls.OfType<PokedexGrid>().Single();
                    var handle = grid.Handle;
                    Verify(grid, "initial");
                    for (int round = 0; round < 20; round++)
                        foreach (int command in new[] { 1, 1, 3, 3, 0, 2, 7, 6 })
                        {
                            SendMessage(grid.Handle, 0x115, new IntPtr(command), IntPtr.Zero);
                            Verify(grid, "native scrollbar before pump " + command);
                            Application.DoEvents();
                            Verify(grid, "native scrollbar after pump " + command);
                        }
                    for (int i = 0; i < 40; i++)
                    {
                        int delta = i % 4 == 3 ? 120 : -120;
                        SendMessage(grid.Handle, 0x20A, new IntPtr((long)(ushort)delta << 16), IntPtr.Zero);
                        Application.DoEvents(); Verify(grid, "native wheel");
                    }
                    foreach (int position in new[] { 50000, 123, 71000, 0, 20000, 81800 })
                    {
                        grid.AutoScrollPosition = new Point(0, position);
                        Application.DoEvents();
                        if (position != 0 && grid.AutoScrollPosition.Y == 0)
                            throw new Exception("Requested scroll position did not move the viewport");
                        Verify(grid, "position");
                    }
                    var search = dex.Controls.OfType<TextBox>().Single();
                    search.Text = "피카츄"; Application.DoEvents();
                    if (grid.AutoScrollPosition.Y != 0) throw new Exception("Search did not reset the scroll position");
                    Verify(grid, "search after deep scrolling");
                    search.Clear(); Application.DoEvents(); Verify(grid, "clear search");
                    dex.Close();
                }
                Console.WriteLine("PASS Pokedex scroll: " + checks + " exact card positions; native scrollbar/wheel, jumps, nested stars, search reset. Isolated memory state.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
