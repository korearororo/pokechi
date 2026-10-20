using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace PokechiDesktop
{
    // Independent Windows GDI+ decoder gate, with no form, hook, or user save.
    internal static class Gen8PreparedDecodeTests
    {
        static int Main(string[] args)
        {
            try
            {
                int files=0,frames=0;
                foreach(string line in File.ReadAllLines(args[0]))
                {
                    if(line.StartsWith("path,")) continue;
                    string[] fields=line.Split(',');
                    using(Image image=Image.FromFile(fields[0]))
                    {
                        int expected=int.Parse(fields[1]),expectedDuration=int.Parse(fields[2]);
                        int count=image.GetFrameCount(FrameDimension.Time);
                        if(count!=expected||image.Width!=int.Parse(fields[3])||image.Height!=int.Parse(fields[4]))
                            throw new Exception("Native dimensions/frames differ: "+fields[0]);
                        byte[] delays=image.GetPropertyItem(0x5100).Value;long total=0;
                        if(delays.Length<count*4) throw new Exception("Native delays missing: "+fields[0]);
                        for(int frame=0;frame<count;frame++)
                        {
                            int delay=BitConverter.ToInt32(delays,frame*4)*10;
                            if(delay<=0) throw new Exception("Nonpositive native frame delay: "+fields[0]);
                            total+=delay;image.SelectActiveFrame(FrameDimension.Time,frame);
                            using(var bitmap=new Bitmap(image.Width,image.Height,PixelFormat.Format32bppArgb))
                            {
                                using(Graphics graphics=Graphics.FromImage(bitmap))
                                {
                                    graphics.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                                    graphics.DrawImageUnscaled(image,0,0);
                                }
                                BitmapData data=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                                try
                                {
                                    int bytes=Math.Abs(data.Stride)*data.Height;
                                    byte[] pixels=new byte[bytes];Marshal.Copy(data.Scan0,pixels,0,bytes);bool visible=false;
                                    for(int y=0;y<data.Height;y++) for(int x=0;x<data.Width;x++)
                                    {
                                        byte alpha=pixels[y*Math.Abs(data.Stride)+x*4+3];
                                        if(alpha!=0&&alpha!=255) throw new Exception("Native partial alpha: "+fields[0]);
                                        if(alpha!=0)
                                        {
                                            visible=true;
                                            if(x==0||y==0||x==data.Width-1||y==data.Height-1)
                                                throw new Exception("Native edge clipping: "+fields[0]);
                                        }
                                    }
                                    if(!visible) throw new Exception("Native empty frame: "+fields[0]);
                                }
                                finally{bitmap.UnlockBits(data);}
                            }
                        }
                        if(total!=expectedDuration) throw new Exception("Native timing differs: "+fields[0]);
                        frames+=count;files++;
                    }
                }
                if(files!=1248) throw new Exception("Incomplete native corpus: "+files);
                Console.WriteLine("PASS Windows GDI+: "+files+" Gen8/Hisui GIFs, "+frames+" decoded frames; exact frame counts/durations/sizes, binary alpha, no empty frames or edge clipping. No windows or user data.");
                return 0;
            }
            catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
    }
}
