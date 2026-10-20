using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace PokechiDesktop
{
    internal static class KeyboardRecoveryTests
    {
        sealed class FakeApi : IKeyboardHookApi
        {
            internal KeyboardHook.HookProc Callback;
            internal int Attempts, Removes, NextCalls, MaxLive, InstallThread, Live;
            internal bool FailInstall, FailRemove, FailRead, FailNext;
            public IntPtr Install(KeyboardHook.HookProc callback)
            {
                Interlocked.Increment(ref Attempts); InstallThread = Thread.CurrentThread.ManagedThreadId;
                if (FailInstall) throw new Win32Exception(5);
                Callback = callback; int live = Interlocked.Increment(ref Live); MaxLive = Math.Max(MaxLive, live);
                return new IntPtr(Attempts);
            }
            public void Remove(IntPtr hook)
            {
                if (FailRemove) throw new Win32Exception(5);
                Interlocked.Increment(ref Removes); Interlocked.Decrement(ref Live);
            }
            public IntPtr Next(int code, IntPtr message, IntPtr data)
            { Interlocked.Increment(ref NextCalls); if (FailNext) throw new Win32Exception(6); return new IntPtr(73); }
            public int ReadKey(IntPtr data) { if (FailRead) throw new InvalidOperationException("sensitive-content-must-not-be-logged"); return Marshal.ReadInt32(data); }
            internal IntPtr Emit(int key, int message = 0x100, int code = 0)
            {
                var ptr = Marshal.AllocHGlobal(4);
                try { Marshal.WriteInt32(ptr,key); return Callback(code,new IntPtr(message),ptr); }
                finally { Marshal.FreeHGlobal(ptr); }
            }
        }
        sealed class Clock { internal long Now; internal long Read() { return Interlocked.Read(ref Now); } internal void Set(long now) { Interlocked.Exchange(ref Now,now); } }
        static int checks;
        static void Check(bool value,string message) { checks++; if(!value) throw new Exception(message); }
        static void Until(Func<bool> ready,string message)
        {
            var limit=DateTime.UtcNow.AddSeconds(5);
            while (true)
            {
                if (ready()) { Check(true,message); return; }
                if (DateTime.UtcNow>=limit) { Check(false,message); return; }
                Thread.Sleep(10);
            }
        }
        static readonly BindingFlags Private = BindingFlags.Instance|BindingFlags.NonPublic;
        static object Call(object target,string name,params object[] args) { return target.GetType().GetMethod(name,Private).Invoke(target,args); }
        [STAThread]
        static int Main()
        {
            try { Run(); Console.WriteLine("PASS: keyboard recovery "+checks+" checks; mocked hook API, real dedicated WinForms worker, isolated progress. No OS input injected."); return 0; }
            catch(Exception error) { Console.Error.WriteLine(error); return 1; }
        }
        static void Run()
        {
            var clock=new Clock(); var api=new FakeApi();
            var hook=new KeyboardHook(api,clock.Read,5000,false);
            try
            {
                Until(()=>hook.IsRegistered,"Initial connection");
                Check(api.InstallThread!=Thread.CurrentThread.ManagedThreadId,"Hook installed on UI thread");
                foreach(int key in new[]{0x41,0x31,0x60,0xBA,0x08,0x09,0x0D,0x20,0x2E}) Check(api.Emit(key)==new IntPtr(73),"Hook chain return");
                foreach(int key in new[]{0x10,0x11,0x12,0x70,0x25}) api.Emit(key);
                api.Emit(0x41,0x101); api.Emit(0x41,0x100,-1); api.Emit(0x41,0x104);
                Check(hook.TakePending(100)==10 && hook.TakePending(100)==0,"Typing-key filter or duplicate drain");
                Check(api.NextCalls==17,"Chain must receive ignored messages too");

                var threads=Enumerable.Range(0,4).Select(_=>new Thread(()=>{for(int i=0;i<250;i++)api.Emit(0x41);})).ToArray();
                foreach(var thread in threads) thread.Start(); foreach(var thread in threads) thread.Join();
                Check(hook.TakePending(256)==256 && hook.TakePending(256)==256 && hook.TakePending(1000)==488,"Concurrent counts lost or exceeded batch size");
                Check(hook.TakePending(100)==0,"Unexpected residual input");
                // A blocked caller/UI does not execute game work in the callback.
                var producer=new Thread(()=>{for(int i=0;i<30;i++){api.Emit(0x41);Thread.Sleep(10);}});
                producer.Start(); Thread.Sleep(1400); producer.Join();
                Check(hook.TakePending(100)==30 && hook.IsRegistered,"UI delay lost input");

                hook.RequestRecovery(InputRecoveryReason.Manual);
                hook.RequestRecovery(InputRecoveryReason.Resume);
                hook.RequestRecovery(InputRecoveryReason.SessionReturn);
                Thread.Sleep(300); Check(api.Attempts==1,"Recovery bypassed five-second minimum");
                api.Emit(0x41); clock.Set(5000);
                Until(()=>api.Attempts==2&&hook.IsRegistered,"Coalesced recovery");
                Check(api.Removes==1&&api.MaxLive==1&&hook.TakePending(10)==1,"Reconnect duplicated hook or cleared pending input");
                clock.Set(100000); Thread.Sleep(300); Check(api.Attempts==2,"Idle time alone must not trigger recovery");

                api.FailRead=true;
                Check(api.Emit(0x41)==new IntPtr(73),"Fault prevented hook-chain forwarding"); api.FailRead=false;
                Until(()=>api.Attempts==3&&hook.IsRegistered,"Callback fault recovery");
                Check(hook.TakePending(10)==0,"Fault counted a key");
                Check(hook.TakeDiagnostics().All(s=>!s.Contains("sensitive-content")),"Exception content logged");

                api.FailRemove=true; clock.Set(105000); hook.RequestRecovery(InputRecoveryReason.Manual);
                Until(()=>hook.TakeDiagnostics().Any(s=>s.Contains("reconnect-failed")),"Removal failure not diagnosed");
                Check(api.Attempts==3&&hook.IsRegistered&&api.Live==1,"Removal failure installed a second hook");
                api.FailRemove=false; api.FailInstall=true; clock.Set(110000);
                Until(()=>api.Attempts==4&&!hook.IsRegistered,"Install failure state");
                Thread.Sleep(300); Check(api.Attempts==4,"Install retry storm");
                api.FailInstall=false; clock.Set(115000);
                Until(()=>api.Attempts==5&&hook.IsRegistered,"Install retry did not recover");
                Check(api.MaxLive==1,"Duplicate listeners");
                api.Emit(0x41); hook.Dispose(); hook.Dispose();
                Check(hook.TakePending(100)==0&&!hook.IsWorkerAlive&&!hook.IsRegistered&&api.Live==0,"Dispose leaked worker/listener/buffer");
                int attempts=api.Attempts; hook.RequestRecovery(InputRecoveryReason.Manual); hook.Maintain(); Thread.Sleep(250);
                Check(api.Attempts==attempts,"Disposed hook restarted");
            }
            finally { api.FailRemove=false; hook.Dispose(); }

            var failedApi=new FakeApi{FailInstall=true}; var failedClock=new Clock();
            using(var failed=new KeyboardHook(failedApi,failedClock.Read,5000,false))
            {
                Until(()=>failedApi.Attempts==1,"Initial failure attempt");
                Check(!failed.IsRegistered&&failed.IsWorkerAlive,"Initial failure crashed worker");
                failedApi.FailInstall=false; failedClock.Set(5000);
                Until(()=>failed.IsRegistered,"Initial failure not recoverable");
            }
            VerifyLifecycle();
            VerifyProgressBoundary();
        }
        static void VerifyLifecycle()
        {
            var api=new FakeApi(); var clock=new Clock();
            using(var hook=new KeyboardHook(api,clock.Read,5000,false))
            {
                Until(()=>hook.IsRegistered,"Lifecycle initial connection");
                clock.Set(5000);
                Call(hook,"SessionChanged",null,new SessionSwitchEventArgs(SessionSwitchReason.SessionLock));
                Call(hook,"PowerChanged",null,new PowerModeChangedEventArgs(PowerModes.Suspend));
                Thread.Sleep(300); Check(api.Attempts==1,"Lock/suspend unexpectedly reconnected");
                Call(hook,"SessionChanged",null,new SessionSwitchEventArgs(SessionSwitchReason.SessionUnlock));
                Until(()=>api.Attempts==2&&hook.IsRegistered,"Unlock did not request recovery");
                clock.Set(10000);
                Call(hook,"PowerChanged",null,new PowerModeChangedEventArgs(PowerModes.Resume));
                Until(()=>api.Attempts==3&&hook.IsRegistered,"Resume did not request recovery");

                hook.TakeDiagnostics(); api.FailRead=true;
                for(int i=0;i<80;i++) api.Emit(0x41);
                api.FailRead=false;
                var lines=hook.TakeDiagnostics();
                Check(lines.Length==32&&lines.All(line=>!line.Contains("sensitive-content")),"Unbounded or sensitive diagnostic queue");
                api.FailNext=true;
                Check(api.Emit(0x41)==IntPtr.Zero,"Chain failure escaped native callback");
                api.FailNext=false;
                Check(hook.TakePending(10)==1,"Chain failure changed accepted count");
                clock.Set(15000);
                Until(()=>api.Attempts==4&&hook.IsRegistered,"Chain failure recovery");

                // End the real worker message loop; Maintain must recreate it.
                var dispatcher=(System.Windows.Forms.Control)typeof(KeyboardHook).GetField("dispatcher",Private).GetValue(hook);
                dispatcher.BeginInvoke((Action)(()=>System.Windows.Forms.Application.ExitThread()));
                Until(()=>!hook.IsWorkerAlive&&!hook.IsRegistered,"Worker shutdown did not clean hook");
                clock.Set(20000); hook.Maintain();
                Until(()=>api.Attempts==5&&hook.IsRegistered&&hook.IsWorkerAlive,"Stopped worker was not recreated");
                Check(api.MaxLive==1,"Worker restart duplicated hooks");
            }
        }
        static void VerifyProgressBoundary()
        {
            string root=Directory.GetCurrentDirectory(); var catalog=new PokemonCatalog(root);
            string directory=Path.Combine(root,"diagnostics","keyboard-state-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory);
            string file=Path.Combine(directory,"state.txt"); string path=catalog.PickPath("snivy",null).Id;
            var state=new PetState{ActiveKey="snivy",HatchKey="snivy",ActivePath=path,Stage=1};
            state.DiscoveredKeys.UnionWith(new[]{"snivy","pikachu"}); state.Save(file);
            var api=new FakeApi(); var clock=new Clock();
            using(var hook=new KeyboardHook(api,clock.Read,5000,false))
            using(var pet=new PetWindow(root,file,false))
            {
                Until(()=>hook.IsRegistered,"Progress test hook");
                typeof(PetWindow).GetField("keyboard",Private).SetValue(pet,hook);
                for(int i=0;i<17;i++)api.Emit(0x41);
                Check((bool)Call(pet,"TrySaveState"),"Save queued input");
                var restored=PetState.Load(file,catalog); Check(restored.Total==17&&restored.Xp==17,"Save omitted pending input");
                for(int i=0;i<11;i++)api.Emit(0x41);
                Call(pet,"SelectPokemonFromPokedex","pikachu",false);
                restored=PetState.Load(file,catalog);
                Check(restored.ActiveKey=="pikachu"&&restored.Total==28&&restored.Progress[path].Xp==28,"Selection assigned earlier typing to the next Pokemon");
                Check(hook.TakePending(100)==0,"Selection left duplicated pending input");
            }
        }
    }
}
