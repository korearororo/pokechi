$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$id = 'PokechiOffline' + [Guid]::NewGuid().ToString('N')
$work = Join-Path $env:TEMP $id
$data = Join-Path $work 'data'
$app = Join-Path $work 'app'
New-Item -ItemType Directory -Path $data,$app | Out-Null

Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

public static class OfflineProcess {
    [StructLayout(LayoutKind.Sequential)]
    struct Caps { public IntPtr Sid, Capabilities; public int Count, Reserved; }
    [StructLayout(LayoutKind.Sequential)]
    struct Startup {
        public int Size;
        public IntPtr Reserved, Desktop, Title;
        public int X, Y, W, H, XChars, YChars, Fill, Flags;
        public short Show, ReservedSize;
        public IntPtr ReservedData, In, Out, Error, Attributes;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo { public IntPtr Process, Thread; public int ProcessId, ThreadId; }
    [DllImport("userenv.dll", CharSet=CharSet.Unicode)]
    static extern int CreateAppContainerProfile(string name, string display, string description, IntPtr caps, int count, out IntPtr sid);
    [DllImport("userenv.dll", CharSet=CharSet.Unicode)]
    public static extern int DeleteAppContainerProfile(string name);
    [DllImport("advapi32.dll")] static extern IntPtr FreeSid(IntPtr sid);
    [DllImport("advapi32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool ConvertStringSidToSid(string text, out IntPtr sid);
    [DllImport("advapi32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool ConvertSidToStringSid(IntPtr sid, out IntPtr text);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr id, IntPtr value, IntPtr size, IntPtr old, IntPtr returned);
    [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool CreateProcess(string app, StringBuilder command, IntPtr process, IntPtr thread, bool inherit, uint flags,
        IntPtr env, string directory, ref Startup startup, out ProcessInfo info);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint ms);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr handle, uint code);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetExitCodeProcess(IntPtr handle, out int code);
    static void Check(bool ok) { if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error()); }
    public static string CreateProfile(string name) {
        IntPtr sid, text;
        int result = CreateAppContainerProfile(name, name, name, IntPtr.Zero, 0, out sid);
        if (result != 0) Marshal.ThrowExceptionForHR(result);
        try {
            Check(ConvertSidToStringSid(sid, out text));
            try { return Marshal.PtrToStringUni(text); } finally { LocalFree(text); }
        } finally { FreeSid(sid); }
    }
    public static int Run(string sidText, string exe, string arguments, string dir) {
        IntPtr sid, size = IntPtr.Zero;
        Check(ConvertStringSidToSid(sidText, out sid));
        InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
        IntPtr list = Marshal.AllocHGlobal(size), value = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Caps)));
        bool initialized = false;
        try {
            Check(InitializeProcThreadAttributeList(list, 1, 0, ref size));
            initialized = true;
            Marshal.StructureToPtr(new Caps { Sid = sid }, value, false);
            Check(UpdateProcThreadAttribute(list, 0, new IntPtr(0x20009), value,
                new IntPtr(Marshal.SizeOf(typeof(Caps))), IntPtr.Zero, IntPtr.Zero));
            var startup = new Startup { Size = Marshal.SizeOf(typeof(Startup)), Attributes = list };
            ProcessInfo info;
            Check(CreateProcess(exe, new StringBuilder("\"" + exe + "\" " + arguments), IntPtr.Zero, IntPtr.Zero,
                false, 0x08080000, IntPtr.Zero, dir, ref startup, out info));
            try {
                if (WaitForSingleObject(info.Process, 30000) != 0) {
                    TerminateProcess(info.Process, 1);
                    throw new TimeoutException("Offline test process timed out");
                }
                int code;
                Check(GetExitCodeProcess(info.Process, out code));
                return code;
            } finally { CloseHandle(info.Thread); CloseHandle(info.Process); }
        } finally {
            if (initialized) DeleteProcThreadAttributeList(list);
            Marshal.FreeHGlobal(list); Marshal.FreeHGlobal(value); LocalFree(sid);
        }
    }
}
'@

$exe = Join-Path $work 'LocalBackupSmoke.exe'
$previousTemp = $env:TEMP
$previousTmp = $env:TMP
try {
    $sid = [OfflineProcess]::CreateProfile($id)
    & icacls.exe $work /grant "*${sid}:(OI)(CI)(RX)" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not grant fixture read access' }
    # File.Replace preserves the destination ACL and requires WRITE_DAC.
    & icacls.exe $data /grant "*${sid}:(OI)(CI)(F)" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not grant fixture write access' }
    Copy-Item -LiteralPath (Join-Path $root 'dist\assets'),(Join-Path $root 'dist\Pokechi.exe') -Destination $app -Recurse
    $compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /codepage:65001 /target:exe /out:$exe (Join-Path $PSScriptRoot 'LocalBackupSmoke.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Offline test compilation failed' }
    $env:TEMP = $env:TMP = $data
    foreach ($phase in @('save','import','restart')) {
        $exit = [OfflineProcess]::Run($sid, $exe, ('"{0}" "{1}" {2}' -f $app,$data,$phase), $work)
        $log = Join-Path $data ($phase + '.log')
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Encoding UTF8 }
        if ($exit -ne 0 -or -not (Test-Path -LiteralPath $log)) { throw "Offline $phase failed ($exit): $work" }
    }
    Write-Output 'PASS: save, import and restart in a Windows AppContainer with zero network capabilities.'
} finally {
    $env:TEMP = $previousTemp
    $env:TMP = $previousTmp
    if ($sid) { [void][OfflineProcess]::DeleteAppContainerProfile($id) }
}
