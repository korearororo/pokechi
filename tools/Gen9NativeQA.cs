using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal sealed class Gen9NativeQA : Form
    {
        readonly string root = AppDomain.CurrentDomain.BaseDirectory;
        readonly PokemonCatalog catalog;
        readonly string output;
        readonly Label status = new Label();
        readonly Panel surface = new Panel();
        readonly Timer timer = new Timer { Interval = 110 };
        readonly List<Sample> samples = new List<Sample>();
        readonly List<string> results = new List<string> { "key,color,direction,sourceFrames,uniqueSourceFrames,timeSamples,uniqueLiveRenders,status" };
        PokemonSpecies[] forms;
        DateTime pageStarted;
        int page;
        int pageDuration;
        PetWindow pet;
        PokedexWindow dex;
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        sealed class Sample
        {
            public string Key, Color, Direction;
            public int Frames, UniqueSource, Count;
            public int Duration;
            public PixelPictureBox Sprite;
            public HashSet<string> Hashes = new HashSet<string>();
        }
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (sender,args) => { Directory.CreateDirectory("diagnostics/gen9-native-qa"); File.WriteAllText("diagnostics/gen9-native-qa/ERROR.txt",args.Exception.ToString()); Application.Exit(); };
            Application.Run(new Gen9NativeQA());
        }
        Gen9NativeQA()
        {
            catalog = new PokemonCatalog(root);
            forms = catalog.ForGeneration(9).ToArray();
            output = Path.Combine(root, "diagnostics", "gen9-native-qa"); Directory.CreateDirectory(output);
            string oldError = Path.Combine(output, "ERROR.txt");
            if (File.Exists(oldError)) File.Move(oldError, Path.Combine(output, "ERROR-prior-" + DateTime.UtcNow.Ticks + ".txt"));
            string oldUi = Path.Combine(output, "UI-RESULT.txt");
            if (File.Exists(oldUi)) File.Delete(oldUi);
            Text = "Pokechi Gen9 Native QA — 격리 검수";
            ClientSize = new Size(880, 760); StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(32,32,40); ForeColor = Color.White;
            Button start = new Button { Text = "834조합 실제 재생 검사", Bounds = new Rectangle(10,10,210,32) };
            start.Click += delegate { timer.Stop(); page=0; results.RemoveRange(1,results.Count-1); LoadPage(); timer.Start(); };
            Button open = new Button { Text = "격리 펫·도감 열기", Bounds = new Rectangle(230,10,190,32) };
            open.Click += delegate { OpenDex(); };
            Button close = new Button { Text = "검수 종료", Bounds = new Rectangle(430,10,110,32) };
            close.Click += delegate { Close(); };
            status.SetBounds(10,48,850,40); status.Text = "사용자 저장·키보드 훅·계정 연결 없이 실제 WinForms 재생을 검사합니다.";
            surface.SetBounds(10,94,860,660);
            Controls.AddRange(new Control[] { start,open,close,status,surface });
            timer.Tick += Tick;
            FormClosed += delegate { timer.Stop(); ClearPage(); if(dex!=null) dex.Dispose(); if(pet!=null) pet.Dispose(); };
            Shown += delegate { using(var g=CreateGraphics()) File.WriteAllText(Path.Combine(output,"display.txt"),"Native form graphics DPI="+g.DpiX+"x"+g.DpiY+"; screen="+Screen.FromControl(this).Bounds); if(Environment.GetCommandLineArgs().Contains("--ui-only")) BeginInvoke((Action)(()=>{ NativeUiProbe(); Close(); })); else if(Environment.GetCommandLineArgs().Contains("--auto")) BeginInvoke((Action)(()=>start.PerformClick())); };
        }
        void ClearPage()
        {
            foreach(var s in samples) { var image=s.Sprite.Image; s.Sprite.Image=null; if(image!=null) image.Dispose(); }
            samples.Clear(); foreach(Control c in surface.Controls.Cast<Control>().ToArray()) c.Dispose();
        }
        void LoadPage()
        {
            ClearPage();
            pageDuration=4500;
            var batch=forms.Skip(page*12).Take(12).ToArray();
            for(int row=0;row<batch.Length;row++)
            {
                var species=batch[row];
                surface.Controls.Add(new Label { Text=species.Key, Bounds=new Rectangle(0,row*54+16,175,24) });
                for(int color=0;color<2;color++) for(int dir=0;dir<3;dir++)
                {
                    bool shiny=color==1; bool walking=dir!=0; int sign=dir==2?-1:1;
                    string path=catalog.Sprite(species.Key,walking,shiny,sign);
                    var image=Image.FromFile(path);
                    int count=image.GetFrameCount(FrameDimension.Time);
                    byte[] delay=image.GetPropertyItem(0x5100).Value;
                    int duration=Enumerable.Range(0,count).Sum(i=>BitConverter.ToInt32(delay,i*4)*10);
                    pageDuration=Math.Max(pageDuration,duration*2+1000);
                    var unique=new HashSet<string>();
                    for(int frame=0;frame<count;frame++) { image.SelectActiveFrame(FrameDimension.Time,frame); using(var bitmap=new Bitmap(image)) using(var stream=new MemoryStream()) { bitmap.Save(stream,ImageFormat.Png); unique.Add(Convert.ToBase64String(stream.ToArray())); } }
                    image.SelectActiveFrame(FrameDimension.Time,0);
                    var sprite=new PixelPictureBox { Image=image, Bounds=new Rectangle(180+(color*3+dir)*108,row*54,50,50), SizeMode=PictureBoxSizeMode.Zoom, BackColor=BackColor,
                        FlipHorizontal=walking&&!catalog.HasNativeLeft(species.Key,shiny)&&PetWindow.FlipWalkSpriteForDirection(species.Key,sign) };
                    surface.Controls.Add(sprite);
                    samples.Add(new Sample { Key=species.Key, Color=shiny?"shiny":"normal", Direction=dir==0?"front":dir==1?"right":"left", Frames=count, Duration=duration, UniqueSource=unique.Count, Sprite=sprite });
                }
            }
            status.Text="실제 재생 "+(page+1)+"/12 — 각 행: 일반 정면·우·좌 / 이로치 정면·우·좌";
            pageStarted=DateTime.UtcNow;
        }
        void Tick(object sender,EventArgs args)
        {
            foreach(var s in samples) using(var bitmap=new Bitmap(50,50)) using(var stream=new MemoryStream())
            {
                s.Sprite.DrawToBitmap(bitmap,new Rectangle(0,0,50,50)); bitmap.Save(stream,ImageFormat.Png);
                s.Hashes.Add(Convert.ToBase64String(stream.ToArray())); s.Count++;
            }
            if((DateTime.UtcNow-pageStarted).TotalMilliseconds<pageDuration) return;
            foreach(var s in samples) results.Add(string.Join(",",s.Key,s.Color,s.Direction,s.Frames,s.UniqueSource,s.Count,s.Hashes.Count,s.UniqueSource==1?"static-source":s.Hashes.Count>1?"pass":"stalled"));
            using(var bitmap=new Bitmap(surface.Width,surface.Height)) { surface.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size)); bitmap.Save(Path.Combine(output,"live-page-"+page.ToString("00")+".png")); }
            File.WriteAllLines(Path.Combine(output,"live-results.csv"),results);
            page++;
            if(page*12<forms.Length) LoadPage();
            else { timer.Stop(); status.Text="完了: "+(results.Count-1)+" 조합 / 멈춤 "+results.Skip(1).Count(r=>r.EndsWith(",stalled"))+". 도감 버튼으로 실제 스크롤·선택 검수를 계속하세요."; if(Environment.GetCommandLineArgs().Contains("--auto")) { NativeUiProbe(); Close(); } }
        }
        void NativeUiProbe()
        {
            OpenDex(); Application.DoEvents();
            typeof(PokedexWindow).GetMethod("SelectGeneration",Flags).Invoke(dex,new object[]{9});
            Application.DoEvents();
            var grid=(PokedexGrid)typeof(PokedexWindow).GetField("grid",Flags).GetValue(dex);
            var buttons=(List<PokedexRegionButton>)typeof(PokedexWindow).GetField("regionButtons",Flags).GetValue(dex);
            if(buttons.Count!=10||buttons[9].Bottom>=411||grid.FilteredCount!=139)
                throw new Exception("Generation filter or layout failed");
            var evidence=new List<string>{"Shown native windows; programmatic control events/scroll properties; no physical mouse/keyboard or real user state."};
            foreach(int percent in new[]{0,50,100})
            {
                int max=Math.Max(0,grid.DisplayRectangle.Height-grid.ClientSize.Height);
                grid.AutoScrollPosition=new Point(0,max*percent/100);Application.DoEvents();
                using(var bitmap=new Bitmap(dex.Width,dex.Height)) {dex.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(Path.Combine(output,"dex-scroll-"+percent+".png"));}
                evidence.Add("scroll="+percent+";position="+(-grid.AutoScrollPosition.Y)+";extent="+max);
            }
            var last=grid.Controls.OfType<PokedexCard>().Single(card=>card.Key=="pecharunt");
            typeof(PokedexCard).GetMethod("ToggleShinyPreview",Flags).Invoke(last,null);
            typeof(PokedexCard).GetMethod("OnMouseClick",Flags).Invoke(last,new object[]{new MouseEventArgs(MouseButtons.Left,1,90,50,0)});
            Application.DoEvents();
            var restored=PetState.Load(Path.Combine(output,"isolated-state.txt"),catalog);
            if(restored.ActiveKey!=last.Key||!restored.ActiveShiny)throw new Exception("Native selection/save failed");
            evidence.Add("last-card shiny -> actual pet -> isolated saved state="+restored.ActiveKey);
            using(var bitmap=new Bitmap(pet.Width,pet.Height)){pet.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(Path.Combine(output,"selected-shiny-pet.png"));}
            File.WriteAllLines(Path.Combine(output,"UI-RESULT.txt"),evidence);
        }
        void OpenDex()
        {
            if(pet==null||pet.IsDisposed)
            {
                string save=Path.Combine(output,"isolated-state.txt");
                var state=PetUiPreview.CreatePreviewState(catalog,"sprigatito");
                state.DiscoveredKeys.UnionWith(forms.Select(s=>s.Key)); state.ShinyKeys.UnionWith(forms.Select(s=>s.Key)); state.Save(save);
                pet=new PetWindow(root,save,false); pet.Text="Pokechi Gen9 isolated pet"; pet.Show();
            }
            typeof(PetWindow).GetMethod("ShowPokedex",Flags).Invoke(pet,null);
            dex=(PokedexWindow)typeof(PetWindow).GetField("pokedex",Flags).GetValue(pet);
        }
    }
}
