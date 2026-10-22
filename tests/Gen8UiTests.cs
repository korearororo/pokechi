using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class Gen8UiTests
    {
        static int checks;
        static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
        static bool VisiblePixel(Bitmap image){for(int y=0;y<image.Height;y++)for(int x=0;x<image.Width;x++)if(image.GetPixel(x,y).A!=0)return true;return false;}
        [STAThread] static int Main()
        {
            try
            {
                string root=Directory.GetCurrentDirectory();var catalog=new PokemonCatalog(root);
                var forms=catalog.ForGeneration(8).ToArray();
                string output=Path.Combine(root,"research/arceus-legend-form","ui-regression-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(output);
                var ledger=new List<string>{"key,region,theme,rarity,frame_body,frame_accent,display_form,render_file"};
                for(int page=0;page<(forms.Length+7)/8;page++)
                using(var sheet=new Bitmap(1040,8*199))
                using(var canvas=Graphics.FromImage(sheet))
                {
                    canvas.Clear(Color.FromArgb(13,21,32));
                    for(int offset=0;offset<8;offset++)
                    {
                        int index=page*8+offset;if(index>=forms.Length)break;var species=forms[index];
                        string themeFile=species.Region=="hisui"?"legends-arceus.png":"gen8-sword-shield.png";
                        Check(species.ThemeIndex==(species.Region=="hisui"?9:8),"Region theme index "+species.Key);
                        Color body,accent;bool rare=LegendaryFrameRenderer.TryGetColors(species,out body,out accent);
                        Check(rare==species.IsRare,"Missing/wrong rare palette "+species.Key);
                        for(int color=0;color<2;color++)
                        using(var image=new Bitmap(520,199))
                        using(var g=Graphics.FromImage(image))
                        using(var theme=Image.FromFile(Path.Combine(root,"assets/generation-themes",themeFile)))
                        {
                            g.Clear(Color.FromArgb(13,21,32));
                            PetWindow.DrawInfoCard(g,theme,species.Name,color==1,"성장 1단계",12345,.42f,"420 / 1000",species);
                            string[] names=PokemonNameLayout.Split(species.Name);string form=PokemonNameLayout.DisplayForm(names[1]);
                            using(var format=new StringFormat{FormatFlags=StringFormatFlags.NoWrap})
                            using(var font=new Font("Malgun Gothic",PokemonNameLayout.FittedFontSize(g,form,7.5f,5.5f,104),FontStyle.Bold))
                                Check(g.MeasureString(form,font,10000,format).Width<=104,"Pet form truncation "+species.Key);
                            string selected=null;bool selectedShiny=false;
                            using(var card=new PokedexCard(species.Key,species.Number,species.Name,8,species.Types,theme,
                                catalog.Sprite(species.Key,false),catalog.Sprite(species.Key,false,true),(key,shiny)=>{selected=key;selectedShiny=shiny;},species.Region))
                            using(var dex=new Bitmap(260,109))
                            {
                                card.Size=new Size(260,109);card.SetDiscovered(true,true,color==1);card.DrawToBitmap(dex,new Rectangle(0,0,260,109));
                                Check(card.IsShowingShiny==(color==1) && card.HasLoadedSprite,"Card color/sprite "+species.Key);
                                typeof(PokedexCard).GetMethod("OnMouseClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(card,new object[]{new MouseEventArgs(MouseButtons.Left,1,120,43,0)});
                                Check(selected==species.Key && selectedShiny==(color==1),"Card selection callback "+species.Key);
                                g.DrawImageUnscaled(dex,0,88);
                            }
                            using(var sprite=Image.FromFile(catalog.Sprite(species.Key,true,color==1,-1)))
                            {
                                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                                g.DrawImage(sprite,new Rectangle(285,20,128,128));
                            }
                            if(rare)
                            {
                                DateTime now=new DateTime(2026,10,20);var particles=new LegendaryEntranceParticles(species,now);
                                using(var drawn=new Bitmap(260,142))using(var pg=Graphics.FromImage(drawn))
                                {particles.Draw(pg,new Point(130,100),now.AddMilliseconds(500),color==1);Check(VisiblePixel(drawn),"Invisible rare particles "+species.Key);g.DrawImageUnscaled(drawn,260,40);}
                                Check(!particles.IsActive(now.AddMilliseconds(1750)),"Particle lifetime "+species.Key);
                            }
                            using(var font=new Font("Consolas",7))g.DrawString(species.Key+(color==1?" shiny":" normal"),font,Brushes.White,262,176);
                            canvas.DrawImageUnscaled(image,color*520,offset*199);
                        }
                        ledger.Add(string.Join(",",new[]{species.Key,species.Region,themeFile,species.Rarity,body.IsEmpty?"":body.ToArgb().ToString("X8"),accent.IsEmpty?"":accent.ToArgb().ToString("X8"),PokemonNameLayout.DisplayForm(PokemonNameLayout.Split(species.Name)[1]),"page-"+page.ToString("00")+".png"}));
                    }
                    sheet.Save(Path.Combine(output,"page-"+page.ToString("00")+".png"),ImageFormat.Png);
                }
                File.WriteAllLines(Path.Combine(output,"mapping.csv"),ledger,new System.Text.UTF8Encoding(false));
                using(var bitmap=new Bitmap(200,30))using(var g=Graphics.FromImage(bitmap))
                using(var font=new Font("Malgun Gothic",8.5f,FontStyle.Bold))
                    Check(g.MeasureString("8세대 · 가라르/히스이",font).Width<=139,"Generation filter label clipping");
                Console.WriteLine("PASS Gen8 UI: "+checks+" checks, "+(forms.Length*2)+" offscreen pet/dex renders, all region themes/rare palettes/particles and color selection callbacks. No visible windows, hooks, user input or data.");return 0;
            }
            catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
    }
}
