using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace PokechiDesktop
{
    internal static class ShutdownCancellationTests
    {
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        [DllImport("user32.dll",CharSet=CharSet.Auto)]
        static extern IntPtr SendMessage(IntPtr window,uint message,IntPtr wParam,IntPtr lParam);
        sealed class FakeApi : IKeyboardHookApi
        {
            internal KeyboardHook.HookProc Callback;
            public IntPtr Install(KeyboardHook.HookProc callback){Callback=callback;return new IntPtr(1);}
            public void Remove(IntPtr handle){}
            public IntPtr Next(int code,IntPtr message,IntPtr data){return IntPtr.Zero;}
            public int ReadKey(IntPtr data){return 0x41;}
            internal void Emit(){Callback(0,new IntPtr(0x100),IntPtr.Zero);}
        }
        static T Get<T>(object target,string field){return(T)target.GetType().GetField(field,Private).GetValue(target);}
        static object Call(object target,string method,params object[] args){return target.GetType().GetMethod(method,Private).Invoke(target,args);}
        static int checks;
        static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
        static void Until(Func<bool> ready,string message)
        {var end=DateTime.UtcNow.AddSeconds(4);while(!ready()&&DateTime.UtcNow<end){Application.DoEvents();Thread.Sleep(10);}Check(ready(),message);}
        sealed class Fixture : IDisposable
        {
            internal readonly PetWindow Pet;
            internal readonly KeyboardHook Hook;
            internal readonly FakeApi Api=new FakeApi();
            internal readonly string File;
            internal readonly System.Windows.Forms.Timer Input,Save,Walk,Cloud;
            internal readonly CancellationTokenSource CloudLifetime;
            internal Fixture(string directory,string name)
            {
                string root=Directory.GetCurrentDirectory();var catalog=new PokemonCatalog(root);
                File=Path.Combine(directory,name+".txt");
                new PetState{ActiveKey="snivy",HatchKey="snivy",ActivePath=catalog.PickPath("snivy",null).Id,Stage=1,Xp=10,Total=10}.Save(File);
                Hook=new KeyboardHook(Api,()=> (long)(Stopwatch.GetTimestamp()*(1000.0/Stopwatch.Frequency)),5000,false);
                Pet=new PetWindow(root,File,false);IntPtr handle=Pet.Handle;
                typeof(PetWindow).GetField("keyboard",Private).SetValue(Pet,Hook);
                Input=Get<System.Windows.Forms.Timer>(Pet,"inputTimer");
                Input.Tick+=delegate{Call(Pet,"ApplyPendingInput",256);};Input.Start();
                Save=Get<System.Windows.Forms.Timer>(Pet,"saveTimer");Walk=Get<System.Windows.Forms.Timer>(Pet,"walkTimer");
                Cloud=new System.Windows.Forms.Timer{Interval=1000};Cloud.Start();
                typeof(PetWindow).GetField("cloudTimer",Private).SetValue(Pet,Cloud);
                CloudLifetime=Get<CancellationTokenSource>(Pet,"cloudLifetime");
                Until(()=>Hook.IsRegistered,"Hook did not start");
            }
            internal void TypeAndSave()
            {
                long before=Get<PetState>(Pet,"state").Total;
                Api.Emit();Until(()=>Get<PetState>(Pet,"state").Total==before+1,"Input after cancelled close was lost");
                Check((bool)Call(Pet,"TrySaveState"),"Save after cancellation");
                Check(PetState.Load(File,new PokemonCatalog(Directory.GetCurrentDirectory())).Total==before+1,"Persist input after cancellation");
            }
            internal void CheckRunning()
            {
                if(Pet.IsDisposed||!Input.Enabled||!Hook.IsWorkerAlive||CloudLifetime.IsCancellationRequested)
                    Console.WriteLine("Runtime: window="+(!Pet.IsDisposed&&Pet.IsHandleCreated)+" input="+Input.Enabled+
                        " save="+Save.Enabled+" walk="+Walk.Enabled+" hook="+Hook.IsWorkerAlive+" cloudCancelled="+CloudLifetime.IsCancellationRequested);
                Check(!Pet.IsDisposed&&Pet.IsHandleCreated,"Cancelled close destroyed window");
                Check(Input.Enabled&&Save.Enabled&&Walk.Enabled,"Cancelled close stopped timers");
                Check(Hook.IsWorkerAlive&&Hook.IsRegistered,"Cancelled close disposed keyboard hook");
                Check(Cloud.Enabled&&!CloudLifetime.IsCancellationRequested,"Cancelled close stopped cloud lifetime");
                Check(Get<NotifyIcon>(Pet,"tray").Visible,"Cancelled close hid tray icon");
            }
            internal void CheckStopped()
            {
                Check(!Hook.IsWorkerAlive&&!Hook.IsRegistered,"Confirmed closure leaked keyboard worker");
                Check(!Input.Enabled&&!Save.Enabled&&!Walk.Enabled,"Confirmed closure left timers running");
                Check(!Cloud.Enabled&&CloudLifetime.IsCancellationRequested,"Confirmed closure left cloud running");
                Check(!Get<NotifyIcon>(Pet,"tray").Visible,"Confirmed closure left tray visible");
            }
            public void Dispose(){Pet.Dispose();Hook.Dispose();Cloud.Dispose();}
        }
        [STAThread]static int Main()
        {
            try
            {
                string directory=Path.Combine(Directory.GetCurrentDirectory(),"diagnostics","shutdown-cancel-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
                // Send lifecycle messages only to our own isolated form handle.
                // Never call an OS shutdown API or send to another process.
                foreach(int flags in new[]{0,unchecked((int)0x80000000),1})
                {
                    using(var fixture=new Fixture(directory,"cancel-"+flags))
                    {
                        fixture.TypeAndSave();
                        CloseReason reason=CloseReason.None;
                        fixture.Pet.FormClosing+=delegate(object sender,FormClosingEventArgs e){reason=e.CloseReason;};
                        for(int repeat=0;repeat<3;repeat++)
                        {
                            IntPtr allowed=SendMessage(fixture.Pet.Handle,0x11,IntPtr.Zero,new IntPtr(flags));
                            Check(allowed!=IntPtr.Zero&&reason==CloseReason.WindowsShutDown,"Framework did not dispatch shutdown query");
                            fixture.CheckRunning();
                            SendMessage(fixture.Pet.Handle,0x16,IntPtr.Zero,new IntPtr(flags));
                            fixture.CheckRunning();fixture.TypeAndSave();
                        }
                        fixture.Pet.Close();fixture.CheckStopped();
                    }
                }
                using(var fixture=new Fixture(directory,"user-cancel"))
                {
                    FormClosingEventHandler cancel=delegate(object sender,FormClosingEventArgs e){e.Cancel=true;};
                    fixture.Pet.FormClosing+=cancel;fixture.Pet.Close();fixture.CheckRunning();fixture.TypeAndSave();
                    fixture.Pet.FormClosing-=cancel;fixture.Pet.Close();fixture.CheckStopped();
                }
                using(var fixture=new Fixture(directory,"session-confirm"))
                {
                    Check(SendMessage(fixture.Pet.Handle,0x11,IntPtr.Zero,IntPtr.Zero)!=IntPtr.Zero,"Confirm query rejected");
                    fixture.CheckRunning();
                    SendMessage(fixture.Pet.Handle,0x16,new IntPtr(1),IntPtr.Zero);
                    Check(fixture.Pet.IsDisposed,"Confirmed session did not close isolated form");fixture.CheckStopped();
                }
                using(var fixture=new Fixture(directory,"direct-dispose"))
                {fixture.Pet.Dispose();fixture.Pet.Dispose();fixture.CheckStopped();}
                Console.WriteLine("PASS: "+checks+" checks; shutdown/logoff/close-app cancellation x3, cancelled user close, confirmed closure, direct disposal, continued input/save and cloud lifetime. Own window messages and mock keyboard only; OS session/network untouched.");return 0;
            }
            catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
    }
}
