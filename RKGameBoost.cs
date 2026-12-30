// RK GameBoost for Windows 11 | .NET Framework 4.8, C# 5
// The UI is read-only until a user reviews and confirms selected targets.
// No startup entries, automatic restore, game launch, scheduled tasks or background agent.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Reflection;
using Microsoft.Win32;
[assembly: AssemblyTitle("RK GameBoost")]
[assembly: AssemblyProduct("RK GameBoost")]
[assembly: AssemblyVersion("1.1.0.0")]
namespace RKGameBoost {
internal class Item {
    public int Id, Session, Parent;
    public string Name="", Path="", App="", ParentName="";
    public long Start, Ram, Ticks;
    public bool Window;
    public double Cpu=-1;
    public bool Same(Item b) {
        return b!=null && Id==b.Id && Start>0 && Start==b.Start && Session==b.Session &&
            Name.Equals(b.Name,StringComparison.OrdinalIgnoreCase) &&
            Path.Length>0 && Path.Equals(b.Path,StringComparison.OrdinalIgnoreCase);
    }
}
internal class Svc {
    public string Key, Title, State, Mode, RegisteredExe="";
    public int Id;
    public bool Stoppable;
}
internal static class Native {
    [StructLayout(LayoutKind.Sequential)] internal struct Mem {
        public uint size,load;
        public ulong total,available,page,freePage,virt,freeVirt,extended;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct ServiceInfo {
        public IntPtr key,title;
        public uint type,state,accept,code,specific,check,wait,pid,flags;
    }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Mem m);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights,bool inherit,int pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p,int flags,StringBuilder buffer,ref int length);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr p);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Entry {
        public uint size,unused,pid;
        public UIntPtr heap;
        public uint module,threads,parent;
        public int priority;
        public uint flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string exe;
    }
    [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint type,uint id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32First(IntPtr snap,ref Entry entry);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32Next(IntPtr snap,ref Entry entry);
    internal static Dictionary<int,int> Parents(){
        var parentMap=new Dictionary<int,int>();
        var h=CreateToolhelp32Snapshot(2,0);
        if(h==new IntPtr(-1))return parentMap;
        try{
            var e=new Entry{size=(uint)Marshal.SizeOf(typeof(Entry))};
            if(Process32First(h,ref e))do{parentMap[(int)e.pid]=(int)e.parent;}while(Process32Next(h,ref e));
        }finally{CloseHandle(h);}
        return parentMap;
    }
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode)] static extern IntPtr OpenSCManager(string m,string db,uint access);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool EnumServicesStatusEx(IntPtr scm,int level,int type,int state,IntPtr data,int size,out int need,out int count,ref int resume,string group);
    [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr p);
    internal static Mem Memory() {
        var m=new Mem(); m.size=(uint)Marshal.SizeOf(m);
        if(!GlobalMemoryStatusEx(ref m)) return new Mem();
        return m;
    }
    internal static string Exe(int id) {
        IntPtr h=OpenProcess(0x1000,false,id); if(h==IntPtr.Zero) return "";
        try { int len=2048; var s=new StringBuilder(len);
            return QueryFullProcessImageName(h,0,s,ref len) ? s.ToString() : "";
        } finally { CloseHandle(h); }
    }
    internal static List<Svc> Services() {
        var list=new List<Svc>(); IntPtr h=OpenSCManager(null,null,5);
        if(h==IntPtr.Zero) return null;
        const int size=256*1024; IntPtr data=Marshal.AllocHGlobal(size);
        try {
            int need,count,index=0,step=Marshal.SizeOf(typeof(ServiceInfo));
            string[] states={"Unknown","Stopped","Starting","Stopping","Running","Resuming","Pausing","Paused"};
            for(int batch=0;batch<20;batch++){
                bool more=!EnumServicesStatusEx(h,0,0x30,3,data,size,out need,out count,ref index,null);
                if(more && (Marshal.GetLastWin32Error()!=234 || count==0)) return null;
                for(int i=0;i<count;i++){
                    ServiceInfo raw=(ServiceInfo)Marshal.PtrToStructure(IntPtr.Add(data,i*step),typeof(ServiceInfo));
                    string k=Marshal.PtrToStringUni(raw.key);
                    if(raw.state==1 && !Policy.Optional.ContainsKey(k)) continue;
                    var x=new Svc { Key=k,Title=Marshal.PtrToStringUni(raw.title)??k,Id=(int)raw.pid,
                        State=raw.state<states.Length?states[raw.state]:"Unknown",
                        Stoppable=raw.state==4 && (raw.accept & 1)!=0 && (raw.type & 0x30)==0x10, Mode="Unknown"};
                    try { using(var sub=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\"+k)){
                        if(sub!=null){ int mode=(int)sub.GetValue("Start",-1);
                            if(Policy.Optional.ContainsKey(k)){
                                string cmd=(sub.GetValue("ImagePath","") as string ?? "").Trim();
                                if(cmd.StartsWith("\"") && cmd.IndexOf('"',1)>1)
                                    x.RegisteredExe=cmd.Substring(1,cmd.IndexOf('"',1)-1);
                                else if(cmd.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))x.RegisteredExe=cmd;
                            }
                            x.Mode=mode==2 ? ((int)sub.GetValue("DelayedAutoStart",0)==1?"Delayed":"Automatic") :
                                mode==3?"Manual":mode==4?"Disabled":"System";
                        }
                    }} catch { }
                    list.Add(x);
                }
                if(!more) return list;
            }
            return null;
        } finally { Marshal.FreeHGlobal(data); CloseServiceHandle(h); }
    }
}
internal class Rule {
    public string Name, Segment;
    public bool Launcher, Suggest, End;
    public Rule(string name,string segment,bool launcher,bool suggest,bool end) {
        Name=name; Segment=segment; Launcher=launcher; Suggest=suggest; End=end;
    }
}
internal class ServiceRule {
    public string App,Exe,Hint;
    public ServiceRule(string app,string exe,string hint){App=app;Exe=exe;Hint=hint;}
}
internal static class Policy {
    internal static int Session=Process.GetCurrentProcess().SessionId;
    internal static int Self=Process.GetCurrentProcess().Id;
    internal static string Win=Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\')+@"\";
    static string PF=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    static string PF86=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
    internal static Dictionary<string,ServiceRule> Optional=new Dictionary<string,ServiceRule>(StringComparer.OrdinalIgnoreCase) {
        {"EABackgroundService",new ServiceRule("EA",PF+@"\Electronic Arts\EA Desktop\EA Desktop\EABackgroundService.exe","EA sign-in, updates and game launches may stop working.")},
        {"Steam Client Service",new ServiceRule("Steam",PF86+@"\Common Files\Steam\steamservice.exe","Steam installation, updates and game launches may fail.")},
        {"SystemUsageReportSvc_QUEENCREEK",new ServiceRule("Intel reporting",PF+@"\Intel\SUR\QUEENCREEK\SurSvc.exe","Interrupts Intel usage reporting. Windows may restart it.")},
        {"IntelCollectorService",new ServiceRule("Intel collection",PF+@"\Intel\CollectorService\collector_service.exe","Interrupts Intel data collection. Windows may restart it.")},
        {"IntelTelemetryAgent",new ServiceRule("Intel telemetry",PF+@"\Intel\TelemetryAgent\telemetry_agent.exe","Interrupts Intel telemetry. Windows may restart it.")}
    };
    internal static readonly string[] Profiles={"Keep all launchers","BlueStacks / standalone","Steam + EA  (A Way Out)","Steam only","EA only","Epic Games only","Ubisoft Connect only","Battle.net only","Riot only","GOG Galaxy only","Xbox / Microsoft Store","Rockstar Games only","BlueStacks only"};
    static readonly string[] keep={"*","","Steam|EA","Steam","EA","Epic Games","Ubisoft Connect","Battle.net","Riot","GOG Galaxy","Xbox|Microsoft Store|Xbox Game Bar","Rockstar Games","BlueStacks Manager|BlueStacks Store"};
    internal static Dictionary<string,Rule> Names=new Dictionary<string,Rule>(StringComparer.OrdinalIgnoreCase);
    internal static Dictionary<string,Rule> Apps=new Dictionary<string,Rule>();
    internal static Dictionary<string,Rule> Packages=new Dictionary<string,Rule>(StringComparer.OrdinalIgnoreCase);
    internal static readonly HashSet<string> MicrosoftApps=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
        "Edge","Teams","Word","Excel","PowerPoint","Access","OneNote","Outlook","OneDrive","Office hub",
        "Microsoft Copilot","Outlook (new)","Microsoft Loop","Microsoft Publisher","Microsoft Visio",
        "Microsoft Project","Sticky Notes","Notepad","Paint","Windows Terminal","PowerToys","Microsoft PC Manager",
        "Microsoft Edge updater UI","Phone Link","Xbox","Xbox Game Bar","Microsoft Store","Widgets","Quick Assist",
        "Photos","Calculator","Clock","Camera","Snipping Tool","Clipchamp","Media Player","Movies & TV",
        "Sound Recorder","Weather","Microsoft News","Microsoft To Do","Maps","Feedback Hub","Get Help",
        "Get Started","Microsoft Journal","Microsoft Whiteboard","Power Automate"
    };
    static readonly HashSet<string> Reserved=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
        "msedgewebview2","ApplicationFrameHost","RuntimeBroker","backgroundTaskHost","dllhost",
        "svchost","explorer","SearchHost","SearchApp","StartMenuExperienceHost","ShellExperienceHost",
        "ShellHost","taskhostw","ctfmon","winlogon","csrss","lsass","services","dwm","sihost",
        "conhost","smss","fontdrvhost","MsMpEng","SecurityHealthService","SecurityHealthSystray",
        "WidgetService","CrossDeviceResume","HD-Player","BstkSVC","GamingServices","GamingServicesNet",
        "OfficeClickToRun","TrustedInstaller","TiWorker"
    };
    static void Add(string app,string names,string seg,bool launcher,bool suggested,bool end){
        var r=new Rule(app,seg,launcher,suggested,end); Apps[app]=r;
        foreach(var n in names.Split('|')) Names[n]=r;
    }
    static void Pack(string app,string families,bool launcher,bool suggested,bool end){
        Rule r;
        if(!Apps.TryGetValue(app,out r)){
            r=new Rule(app,"",launcher,suggested,end);Apps.Add(app,r);
        }
        foreach(var family in families.Split('|')) Packages[family]=r;
    }
    static Policy(){
        Add("ChatGPT","ChatGPT",@"\OpenAI.ChatGPT_|\ChatGPT\|\OpenAI\|\OpenAI.Codex_",false,true,true);
        Add("Brave","brave",@"\BraveSoftware\",false,true,true);
        Add("Chrome","chrome",@"\Google\Chrome\",false,true,true);
        Add("Edge","msedge",@"\Microsoft\Edge\",false,true,true);
        Add("Firefox","firefox",@"\Mozilla Firefox\|\Mozilla.Firefox_",false,true,true);
        Add("Opera","opera|opera_gx",@"\Opera\|\Opera GX\",false,true,true);
        Add("Spotify","Spotify",@"\Spotify\|\SpotifyAB.SpotifyMusic_",false,true,true);
        Add("WhatsApp","WhatsApp|WhatsApp.Root",@"\5319275A.WhatsApp|\WhatsApp\",false,true,true);
        Add("Teams","Teams|ms-teams",@"\Microsoft\Teams\|\MSTeams_",false,true,true);
        Add("Telegram","Telegram",@"\Telegram Desktop\|\TelegramMessenger",false,true,true);
        Add("Slack","slack",@"\slack\|\91750D7E.Slack",false,true,true);
        Add("Discord","Discord|DiscordPTB|DiscordCanary",@"\Discord\|\DiscordPTB\|\DiscordCanary\",false,false,true);
        Add("OBS Studio","obs64|obs32",@"\obs-studio\",false,false,false);
        Add("Word","WINWORD",@"\Microsoft Office\",false,false,false);
        Add("Excel","EXCEL",@"\Microsoft Office\",false,false,false);
        Add("PowerPoint","POWERPNT",@"\Microsoft Office\",false,false,false);
        Add("Access","MSACCESS",@"\Microsoft Office\",false,false,false);
        Add("OneNote","ONENOTE",@"\Microsoft Office\",false,false,false);
        Add("Outlook","OUTLOOK",@"\Microsoft Office\",false,false,false);
        Add("Mendeley","MendeleyDesktop|Mendeley Reference Manager|mendeley-reference-manager",@"\Mendeley",false,false,false);
        Add("Visual Studio Code","Code",@"\Microsoft VS Code\",false,false,false);
        Add("VLC","vlc",@"\VideoLAN\VLC\",false,true,true);
        Add("Zoom","Zoom",@"\Zoom\",false,false,true);
        Add("Notion","Notion",@"\Notion\",false,false,false);
        Add("Steam","steam|steamwebhelper",@"\Steam\",true,true,true);
        Add("EA","EADesktop|EALauncher|EACefSubProcess|EALaunchHelper|EALocalHostSvc",@"\EA Desktop\",true,true,true);
        Add("Epic Games","EpicGamesLauncher|EpicWebHelper",@"\Epic Games\Launcher\",true,true,true);
        Add("Ubisoft Connect","UbisoftConnect|upc|UplayWebCore",@"\Ubisoft Game Launcher\",true,true,true);
        Add("Battle.net","Battle.net|Battle.net Helper",@"\Battle.net\",true,true,true);
        Add("GOG Galaxy","GalaxyClient|GalaxyClient Helper",@"\GOG Galaxy\",true,true,true);
        Add("Riot","RiotClientUx|RiotClientUxRender",@"\Riot Client\",true,true,false);
        // Known desktop applications. Work, sync, recordings and launchers requiring
        // another service are never automatically force-closed.
        Add("OneDrive","OneDrive",@"\Microsoft OneDrive\",false,false,false);
        Add("Office hub","OfficeHub|Microsoft.MicrosoftOfficeHub",@"\Microsoft Office\",false,true,true);
        Add("Microsoft Copilot","Copilot",@"\Microsoft.Copilot_|\Microsoft Copilot\",false,true,true);
        Add("Outlook (new)","olk",@"\Microsoft.OutlookForWindows_",false,false,false);
        Add("Microsoft Loop","Loop",@"\Microsoft Loop\",false,false,false);
        Add("Microsoft Publisher","MSPUB",@"\Microsoft Office\",false,false,false);
        Add("Microsoft Visio","VISIO",@"\Microsoft Office\",false,false,false);
        Add("Microsoft Project","WINPROJ",@"\Microsoft Office\",false,false,false);
        Add("Sticky Notes","Microsoft.Notes",@"\Microsoft.MicrosoftStickyNotes_",false,false,false);
        Add("Notepad","Notepad",@"\Microsoft.WindowsNotepad_",false,false,false);
        Add("Paint","mspaint",@"\Microsoft.Paint_",false,false,false);
        Add("Windows Terminal","WindowsTerminal",@"\Microsoft.WindowsTerminal_",false,false,false);
        Add("PowerToys","PowerToys|PowerToys.Settings|PowerToys.PowerLauncher|PowerToys.Awake",@"\PowerToys\",false,false,false);
        Add("Microsoft PC Manager","MSPCManager",@"\Microsoft PC Manager\|\Microsoft.MicrosoftPCManager_",false,false,false);
        Add("Phone Link","PhoneExperienceHost|YourPhone",@"\Microsoft.YourPhone_",false,false,true);
        Add("Xbox","XboxPcApp|XboxApp",@"\Microsoft.GamingApp_|\Microsoft.XboxApp_",true,false,true);
        Add("Xbox Game Bar","GameBar|GameBarFTServer|XboxGameBarWidgets",@"\Microsoft.XboxGamingOverlay_",true,false,false);
        Add("Microsoft Store","WinStore.App",@"\Microsoft.WindowsStore_",true,false,false);
        Add("Widgets","Widgets",@"\MicrosoftWindows.Client.WebExperience_",false,false,false);
        Add("Quick Assist","QuickAssist",@"\MicrosoftCorporationII.QuickAssist_",false,false,false);
        Add("Rockstar Games","Launcher|LauncherPatcher|SocialClubHelper",@"\Rockstar Games\Launcher\|\Rockstar Games\Social Club\",true,false,false);
        Add("BlueStacks Manager","HD-MultiInstanceManager",@"\BlueStacks_nxt\",true,false,false);
        Add("BlueStacks Store","BlueStacks X|BlueStacksAppplayerWeb",@"\BlueStacks X\|\BlueStacks_nxt\",true,false,false);
        Add("Battle launcher","REDSlauncher",@"\REDlauncher\",true,false,false);
        Add("NVIDIA App","NVIDIA App|NVIDIA Share",@"\NVIDIA Corporation\NVIDIA app\|\NVIDIA Corporation\NVIDIA GeForce Experience\",false,false,false);
        Add("Adobe Reader","AcroRd32|Acrobat",@"\Adobe\Acrobat",false,false,false);
        Add("Adobe Creative Cloud","Creative Cloud|CCXProcess",@"\Adobe\Adobe Creative Cloud\",false,false,false);
        Add("Dropbox","Dropbox",@"\Dropbox\",false,false,false);
        Add("Google Drive","GoogleDriveFS",@"\Google\Drive File Stream\",false,false,false);
        Add("WinRAR","WinRAR",@"\WinRAR\",false,false,false);
        Add("7-Zip","7zFM",@"\7-Zip\",false,false,false);
        Add("FreeCommander","FreeCommander",@"\FreeCommander",false,false,false);
        Add("MPC","mpc-hc|mpc-hc64",@"\MPC-HC\",false,true,true);
        Add("Thunderbird","thunderbird",@"\Mozilla Thunderbird\",false,false,false);
        Add("TIDAL","TIDAL",@"\TIDAL\",false,true,true);
        Add("Signal","Signal",@"\signal-desktop\|\Signal\",false,false,true);
        Add("qBittorrent","qbittorrent",@"\qBittorrent\",false,false,false);
        // Recognize the package's installation directory, including helper EXEs
        // that have a different name. Shared runtime or system hosts remain protected.
        Pack("ChatGPT","OpenAI.ChatGPT|OpenAI.Codex",false,true,true);
        Pack("Microsoft Copilot","Microsoft.Copilot",false,true,true);
        Pack("Office hub","Microsoft.MicrosoftOfficeHub|Microsoft.Microsoft365",false,true,true);
        Pack("OneNote","Microsoft.Office.OneNote",false,false,false);
        Pack("Outlook (new)","Microsoft.OutlookForWindows",false,false,false);
        Pack("Microsoft Loop","Microsoft.MicrosoftLoop",false,false,false);
        Pack("Teams","MSTeams|MicrosoftTeams",false,true,true);
        Pack("Phone Link","Microsoft.YourPhone",false,false,true);
        Pack("Xbox","Microsoft.GamingApp|Microsoft.XboxApp",true,false,true);
        Pack("Xbox Game Bar","Microsoft.XboxGamingOverlay|Microsoft.XboxGameOverlay",true,false,false);
        Pack("Microsoft Store","Microsoft.WindowsStore",true,false,false);
        Pack("Widgets","MicrosoftWindows.Client.WebExperience",false,false,false);
        Pack("Photos","Microsoft.Windows.Photos",false,false,false);
        Pack("Paint","Microsoft.Paint|Microsoft.MSPaint",false,false,false);
        Pack("Notepad","Microsoft.WindowsNotepad",false,false,false);
        Pack("Calculator","Microsoft.WindowsCalculator",false,true,true);
        Pack("Clock","Microsoft.WindowsAlarms",false,false,false);
        Pack("Camera","Microsoft.WindowsCamera",false,false,false);
        Pack("Snipping Tool","Microsoft.ScreenSketch",false,false,false);
        Pack("Windows Terminal","Microsoft.WindowsTerminal|Microsoft.WindowsTerminalPreview",false,false,false);
        Pack("Sticky Notes","Microsoft.MicrosoftStickyNotes",false,false,false);
        Pack("Clipchamp","Clipchamp.Clipchamp",false,false,false);
        Pack("Media Player","Microsoft.ZuneMusic",false,true,true);
        Pack("Movies & TV","Microsoft.ZuneVideo",false,true,true);
        Pack("Sound Recorder","Microsoft.WindowsSoundRecorder",false,false,false);
        Pack("Weather","Microsoft.BingWeather",false,true,true);
        Pack("Microsoft News","Microsoft.BingNews",false,true,true);
        Pack("Microsoft To Do","Microsoft.Todos",false,false,false);
        Pack("Maps","Microsoft.WindowsMaps",false,true,true);
        Pack("Feedback Hub","Microsoft.WindowsFeedbackHub",false,true,true);
        Pack("Get Help","Microsoft.GetHelp",false,true,true);
        Pack("Get Started","Microsoft.Getstarted",false,true,true);
        Pack("Microsoft Journal","Microsoft.MicrosoftJournal",false,false,false);
        Pack("Microsoft Whiteboard","Microsoft.Whiteboard",false,false,false);
        Pack("Quick Assist","MicrosoftCorporationII.QuickAssist",false,false,false);
        Pack("Microsoft PC Manager","Microsoft.MicrosoftPCManager",false,false,false);
        Pack("Power Automate","Microsoft.PowerAutomateDesktop",false,false,false);
        Pack("WhatsApp","5319275A.WhatsAppDesktop",false,true,true);
        Pack("Spotify","SpotifyAB.SpotifyMusic",false,true,true);
        Pack("Slack","91750D7E.Slack",false,true,true);
    }
    internal static bool Kept(string app,int profile){
        if(!Apps.ContainsKey(app)||!Apps[app].Launcher) return false;
        return profile<0 || profile>=keep.Length || keep[profile]=="*" || keep[profile].Split('|').Contains(app);
    }
    internal static string Match(Item p) {
        Rule r;
        if(p.Id<=4 || p.Id==Self || p.Session!=Session || p.Session<=0 || p.Start==0 ||
            p.Path.Length==0 || p.Path.StartsWith(Win,StringComparison.OrdinalIgnoreCase) ||
            Reserved.Contains(p.Name)) return "";
        if(!String.Equals(Path.GetFileName(p.Path),p.Name+".exe",StringComparison.OrdinalIgnoreCase)) return "";
        // A package directory is distinct from the Windows component directories.
        // Only explicitly reviewed package identities are eligible.
        string prefix=PF.TrimEnd('\\')+@"\WindowsApps\";
        if(p.Path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)){
            string tail=p.Path.Substring(prefix.Length);int sep=tail.IndexOf('\\');
            if(sep>0){
                string folder=tail.Substring(0,sep);int ver=folder.IndexOf('_');
                if(ver>0 && Packages.TryGetValue(folder.Substring(0,ver),out r))return r.Name;
            }
        }
        if(Names.TryGetValue(p.Name,out r) && r.Segment.Length>0 && r.Segment.Split('|').Any(s=>p.Path.IndexOf(s,StringComparison.OrdinalIgnoreCase)>=0))return r.Name;
        return "";
    }
    internal static string ServiceBlock(Svc s,Snapshot scan,int profile) {
        ServiceRule rule;
        if(!Optional.TryGetValue(s.Key,out rule)) return "View only";
        if(s.State!="Running") return s.State;
        if(!s.Stoppable || s.Id<=4 || !scan.ServiceOK) return "View only";
        if(Kept(rule.App,profile)) return "Kept for game";
        if(scan.Svcs.Count(v=>v.Id==s.Id)!=1) return "Shared host";
        if(scan.Items.Any(p=>p.Session>0 && Names.ContainsKey(p.Name) && Names[p.Name].Name==rule.App)) return "Exit "+rule.App+" first";
        var host=scan.Items.Find(p=>p.Id==s.Id);
        if(host==null || host.Session!=0 || !String.Equals(host.Name,Path.GetFileNameWithoutExtension(rule.Exe),StringComparison.OrdinalIgnoreCase)) return "Unverified host";
        // The Windows service manager supplies the exact host PID. A standard user
        // may only see the executable name and the registered service path.
        string source=String.IsNullOrEmpty(host.Path)?s.RegisteredExe:host.Path;
        if(!String.Equals(source,rule.Exe,StringComparison.OrdinalIgnoreCase))return "Unverified host";
        return "";
    }
}


internal class Snapshot {
    internal List<Item> Items=new List<Item>();
    internal List<Svc> Svcs=new List<Svc>();
    internal bool ServiceOK; internal Native.Mem Mem; internal DateTime Time;
    internal static Item Read(Process p,bool window) {
        Item row=new Item{Id=p.Id,Session=-1};
        try{row.Name=p.ProcessName;}catch{row.Name="Process "+p.Id;}
        try{row.Session=p.SessionId;}catch{}
        try{row.Ram=p.WorkingSet64;}catch{}
        try{row.Ticks=p.TotalProcessorTime.Ticks;}catch{row.Ticks=-1;}
        try{row.Start=p.StartTime.ToUniversalTime().Ticks;}catch{}
        if(row.Id>4)row.Path=Native.Exe(row.Id);
        row.App=Policy.Match(row);
        if(window && row.Session==Policy.Session && row.Id!=Policy.Self)try{row.Window=p.MainWindowHandle!=IntPtr.Zero;}catch{}
        return row;
    }
    internal static Snapshot Take(bool sample=true) {
        var s=new Snapshot();
        var times=new Dictionary<int,long>(); var clock=Stopwatch.StartNew();
        if(sample){
            foreach(var p in Process.GetProcesses())using(p){try{times[p.Id]=p.TotalProcessorTime.Ticks;}catch{}}
            clock.Restart(); System.Threading.Thread.Sleep(560);
        }
        var list=Native.Services(); s.ServiceOK=list!=null; if(s.ServiceOK)s.Svcs=list;
        var ids=new HashSet<int>(s.Svcs.Select(x=>x.Id).Where(id=>id>0));
        foreach(var p in Process.GetProcesses())using(p){try{
            var i=Read(p,sample);
            if(ids.Contains(i.Id)) i.App="";
            long t; if(i.Id!=0 && i.Ticks>=0 && times.TryGetValue(i.Id,out t) && i.Ticks>=t)
                i.Cpu=Math.Min(100.0,(i.Ticks-t)*100.0/(Math.Max(1,clock.Elapsed.Ticks)*Environment.ProcessorCount));
            s.Items.Add(i);
        } catch{}}
        var links=Native.Parents();
        var byId=s.Items.ToLookup(p=>p.Id);
        foreach(var p in s.Items){
            int parent;
            if(!links.TryGetValue(p.Id,out parent)||parent<=0)continue;
            p.Parent=parent;
            var found=byId[parent].FirstOrDefault();
            if(found!=null && found.Start>0 && p.Start>0 && found.Start<=p.Start)p.ParentName=found.Name;
        }
        s.Mem=Native.Memory(); s.Time=DateTime.Now;
        return s;
    }
    internal IEnumerable<IGrouping<string,Item>> Groups() {
        return Items.Where(x=>x.App!="").GroupBy(x=>x.App).OrderByDescending(g=>g.Sum(p=>p.Ram));
    }
}
internal class Attempt {
    internal string Name,Note="",Service="";
    internal List<Item> Original=new List<Item>(),Latest=new List<Item>();
    internal bool Gone,Returned;
    internal string Result="Waiting";
    internal bool CanEnd {get{return Service=="" && Policy.Apps.ContainsKey(Name) && Policy.Apps[Name].End && Latest.Count>0;}}
    internal void Update(Snapshot s) {
        if(Service!=""){
            if(!s.ServiceOK){Result="Unavailable";return;}
            var item=s.Svcs.Find(z=>z.Key==Service);
            if(item==null){Result="Unavailable";return;}
            Latest=s.Items.Where(x=>x.Id==item.Id && x.Id>0).ToList();
            if(item.State=="Stopped"){Gone=true;Result="Stopped";return;}
            if(item.State!="Running"){Result=item.State;return;}
            if(Gone || (Original.Count>0 && item.Id!=Original[0].Id)) Returned=true;
            Result=Returned?"Reappeared":"Still running";return;
        }
        Latest=s.Items.Where(p=>p.App==Name).ToList();
        if(Latest.Count==0){Gone=true;Result="Closed";return;}
        if(Gone) Returned=true;
        Result=Returned?"Reappeared":Latest.Any(n=>Original.Any(o=>o.Same(n)))?"Still open":"New processes";
    }
}
internal static class Actions {
    // Act on the exact instances displayed at review time. Never follow child trees or wildcards.
    internal static void CloseApps(List<Attempt> jobs,int profile,bool force){
        foreach(var group in jobs) {
            if(!Policy.Apps.ContainsKey(group.Name) || Policy.Kept(group.Name,profile) || (force&&!Policy.Apps[group.Name].End))continue;
            int requested=0,errors=0;
            foreach(var old in group.Original) {
                try{ using(Process p=Process.GetProcessById(old.Id)){
                    var now=Snapshot.Read(p,true);
                    if(!old.Same(now)||now.App!=group.Name||p.HasExited)continue;
                    if(force){p.Kill();requested++;}
                    else if(now.Window && p.CloseMainWindow())requested++;
                }} catch(ArgumentException){}catch(InvalidOperationException){}catch{errors++;}
            }
            group.Note=errors>0?"Some requests were denied":requested==0?"No reachable window":"Request sent";
        }
    }
    internal static void StopOne(Attempt a,int profile){
        // Only the system Service Controller receives elevation. No config/start commands.
        var fresh=Snapshot.Take(false);
        var s=fresh.Svcs.Find(z=>z.Key==a.Service);
        if(s==null || Policy.ServiceBlock(s,fresh,profile)!="" || !a.Original.Any(p=>p.Id==s.Id)){
            a.Note="State changed. Refresh first.";return;}
        var rule=Policy.Optional.Keys.First(k=>String.Equals(k,s.Key,StringComparison.OrdinalIgnoreCase));
        try {
            var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"sc.exe"),"stop \""+rule+"\""){
                UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden};
            using(var proc=Process.Start(start)){
                if(proc==null || !proc.WaitForExit(10000)){a.Note="Check status";return;}
                a.Note=proc.ExitCode==0?"Stop requested":"Stop declined ("+proc.ExitCode+")";
            }
        }catch(System.ComponentModel.Win32Exception ex){a.Note=ex.NativeErrorCode==1223?"Cancelled":"Request blocked";}
        catch{a.Note="Request failed";}
    }
}
internal class Table : DataGridView {
    internal Table(){DoubleBuffered=true;}
}
internal class MainForm:Form {
    static Color C(string hex){ return ColorTranslator.FromHtml("#"+hex); }
    static Color Back=C("10151D"), Surface=C("19222F"), BorderC=C("2B3647"), Fore=C("F2F6FB"), Muted=C("ADBDD0"), Mint=C("67E5BD"), Amber=C("FFCA80");
    static Font F(float size,bool bold=false){return new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Point);}
    readonly Label ram=new Label(),title=new Label(),sub=new Label(),hint=new Label(),summary=new Label(),status=new Label();
    readonly Button[] tabs=new Button[4];
    readonly Button primary=new Button(),rescan=new Button(),suggest=new Button(),clear=new Button(),finish=new Button(),multi=new Button();
    bool justBackground=false;
    readonly ComboBox profile=new ComboBox();
    readonly Table table=new Table();
    readonly HashSet<string> selected=new HashSet<string>(),endSelection=new HashSet<string>();
    string servicePick="";
    internal List<Attempt> results=new List<Attempt>();
    internal Snapshot scan; int page=0; bool busy=false,initial=true;
    long before=-1;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=2800};
    DateTime until=DateTime.MinValue;
    internal bool TestOnly;
    internal MainForm(bool test=false){
        TestOnly=test;
        Text="RK GameBoost"; BackColor=Back; ForeColor=Fore; Font=F(10);
        AutoScaleMode=AutoScaleMode.None; StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(984,606); MinimumSize=new Size(845,554);
        try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
        MakeLabel(title,"RK GameBoost",66,13,265,38,20,Fore,true);
        MakeLabel(sub,"Choose apps to close before you open your game.",26,54,530,24,10,Muted);
        MakeLabel(ram,"Checking RAM...",ClientSize.Width-369,20,342,38,13,Mint,true);
        ram.TextAlign=ContentAlignment.MiddleRight;ram.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        string[] tabNames={"Apps","Services","All processes","Results"};
        for(int i=0;i<4;i++){
            int x=i; tabs[i]=new Button(); ButtonStyle(tabs[i],tabNames[i],26+137*i,89,131,35,false);
            tabs[i].Click+=delegate{Switch(x);};
        }
        ButtonStyle(rescan,"Refresh",ClientSize.Width-143,89,117,35,false);
        rescan.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        rescan.Click+=async delegate{await RefreshData();};
        profile.DropDownStyle=ComboBoxStyle.DropDownList;profile.FlatStyle=FlatStyle.Flat;profile.ForeColor=Fore;profile.BackColor=Surface;
        profile.Font=F(11);profile.SetBounds(26,142,266,32);profile.Items.AddRange(Policy.Profiles);
        profile.SelectedIndex=0;Controls.Add(profile);
        profile.SelectedIndexChanged+=delegate{servicePick="";endSelection.Clear();PickSuggested();Render();};
        ButtonStyle(suggest,"Select apps  \u25BE",306,139,159,33,false);
        ButtonStyle(clear,"Clear",474,139,72,33,false);
        ButtonStyle(multi,"",26,139,183,33,false);
        multi.Click+=delegate{
            if(page==2)justBackground=!justBackground;
            else if(page==3){
                if(endSelection.Count>0)endSelection.Clear();
                else foreach(var a in results)if(a.CanEnd&&!Policy.Kept(a.Name,profile.SelectedIndex))endSelection.Add(a.Name);
            }
            Render();
        };
        var selectionMenu=new ContextMenuStrip();
        selectionMenu.BackColor=Surface;selectionMenu.ForeColor=Fore;selectionMenu.Font=F(10);
        selectionMenu.Items.Add("Suggested apps",null,delegate{PickSuggested();Render();});
        selectionMenu.Items.Add("All eligible apps",null,delegate{PickAll(false);Render();});
        selectionMenu.Items.Add("Microsoft & Windows apps",null,delegate{PickAll(true);Render();});
        suggest.Click+=delegate{selectionMenu.Show(suggest,new Point(0,suggest.Height));};
        clear.Click+=delegate{selected.Clear(); Render();};
        MakeLabel(hint,"",559,135,ClientSize.Width-585,40,9.5f,Muted);
        hint.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right;
        table.SetBounds(26,185,ClientSize.Width-52,ClientSize.Height-287);
        table.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
        table.Font=F(10); table.ReadOnly=true; table.AllowUserToAddRows=false;table.AllowUserToDeleteRows=false;
        table.AllowUserToResizeRows=false;table.AllowUserToResizeColumns=true;
        table.RowHeadersVisible=false;table.MultiSelect=false;table.BackgroundColor=Surface;
        table.BorderStyle=BorderStyle.None;table.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
        table.GridColor=BorderC;table.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;
        table.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        table.ColumnHeadersHeight=34;table.RowTemplate.Height=37;table.EnableHeadersVisualStyles=false;
        table.SelectionMode=DataGridViewSelectionMode.FullRowSelect;table.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
        table.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{Font=F(9,true),BackColor=BorderC,ForeColor=Muted,SelectionBackColor=BorderC,SelectionForeColor=Muted,Padding=new Padding(7,0,0,0)};
        table.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Surface,ForeColor=Fore,SelectionBackColor=C("284052"),SelectionForeColor=Fore,Padding=new Padding(7,0,0,0)};
        table.CellClick+=delegate(object sender,DataGridViewCellEventArgs e){if(e.RowIndex>=0)Toggle(e.RowIndex);};
        table.KeyDown+=delegate(object sender, KeyEventArgs e){if(e.KeyCode==Keys.Space && table.CurrentCell!=null){Toggle(table.CurrentCell.RowIndex);e.Handled=true;e.SuppressKeyPress=true;}};
        Controls.Add(table);
        MakeLabel(summary,"",26,ClientSize.Height-91,ClientSize.Width-54,27,10,Fore,true);
        summary.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
        MakeLabel(status,"Reading process list...",26,ClientSize.Height-62,ClientSize.Width-410,48,9.5f,Muted);
        status.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
        ButtonStyle(finish,"Exit",ClientSize.Width-354,ClientSize.Height-59,95,40,false);
        ButtonStyle(primary,"Close selected",ClientSize.Width-248,ClientSize.Height-59,222,40,true);
        primary.Anchor=finish.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
        finish.Click+=delegate{Close();};
        primary.Click+=async delegate{await ApplyChoice();};
        timer.Tick+=async delegate{if(busy)return;if(DateTime.UtcNow>=until)timer.Stop();await RefreshData();};
        FormClosed+=delegate{timer.Stop();timer.Dispose();selectionMenu.Dispose();};
        Shown+=async delegate{if(!TestOnly)await RefreshData();};
        Render();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(Icon!=null)e.Graphics.DrawIcon(Icon,new Rectangle(26,17,32,32));
    }
    void MakeLabel(Label l,string text,int x,int y,int w,int h,float size,Color fc,bool bold=false){
        l.Text=text;l.AutoSize=false;l.Font=F(size,bold);l.ForeColor=fc;l.TextAlign=ContentAlignment.MiddleLeft;
        l.SetBounds(x,y,w,h);Controls.Add(l);
    }
    void ButtonStyle(Button b,string label,int x,int y,int w,int h,bool action){
        b.Text=label;b.Font=F(10,true);b.SetBounds(x,y,w,h);b.FlatStyle=FlatStyle.Flat;
        b.FlatAppearance.BorderSize=0;b.UseVisualStyleBackColor=false;b.UseMnemonic=false;
        b.BackColor=action?Mint:Surface;b.ForeColor=action?Back:Fore;b.Cursor=Cursors.Hand;Controls.Add(b);
    }
    internal void Switch(int i){page=i;Render();}
    internal void Choose(int i){profile.SelectedIndex=i;}
    internal void PickSuggested(){
        selected.Clear();
        if(scan!=null)foreach(var g in scan.Groups())if(Policy.Apps[g.Key].Suggest && !Policy.Kept(g.Key,profile.SelectedIndex))selected.Add(g.Key);
    }
    internal void PickAll(bool microsoftOnly){
        selected.Clear();
        if(scan!=null)foreach(var g in scan.Groups())
            if(!Policy.Kept(g.Key,profile.SelectedIndex) && (!microsoftOnly || Policy.MicrosoftApps.Contains(g.Key)))
                selected.Add(g.Key);
    }
    void Columns(string headers,params int[] weights){
        table.Rows.Clear();table.Columns.Clear();var cols=headers.Split('|');
        for(int i=0;i<cols.Length;i++){
            var c=new DataGridViewTextBoxColumn{HeaderText=cols[i],Name="c"+i,FillWeight=weights[i],ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable};
            if(i==0 && page!=2){c.AutoSizeMode=DataGridViewAutoSizeColumnMode.None;c.Width=43;c.DefaultCellStyle.Font=F(14,true);c.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleCenter;c.DefaultCellStyle.Padding=Padding.Empty;}
            table.Columns.Add(c);
        }
    }
    void AddRow(string key,string tooltip,Color tone,params object[] values){
        var r=table.Rows[table.Rows.Add(values)];r.Tag=key;
        if(key!=null)r.Cells[0].Style.ForeColor=Mint;
        r.Cells[values.Length-1].Style.ForeColor=tone;
        foreach(DataGridViewCell c in r.Cells)c.ToolTipText=tooltip;
    }
    internal void Toggle(int row){
        if(busy||row<0||row>=table.Rows.Count)return;
        var r=table.Rows[row];string key=r.Tag as string;if(key==null)return;
        if(page==1){
            servicePick=servicePick==key?"":key;
            foreach(DataGridViewRow v in table.Rows) if(v.Tag!=null)v.Cells[0].Value=Mark(servicePick==(string)v.Tag);
        }else{
            var set=page==0?selected:endSelection;
            if(!set.Add(key))set.Remove(key);
            r.Cells[0].Value=Mark(set.Contains(key));
        }
        UpdateFooter();
    }
    static string Mark(bool on){return on?"\u2611":"\u2610";}
    static string SizeMB(long bytes){return (bytes/1048576.0).ToString("N1")+" MB";}
    static string CpuText(IEnumerable<Item> group){
        var c=group.Where(p=>p.Cpu>=0).ToList();
        return c.Count==0?"--":c.Sum(p=>p.Cpu).ToString("0.0")+"%";
    }
    static string Quantity(int n,string singular,string plural){return n.ToString()+" "+(n==1?singular:plural);}
    static string Detail(IEnumerable<Item> group){
        return String.Join(Environment.NewLine,group.Select(p=>p.Name+".exe   #"+p.Id+
            (p.ParentName!="" && p.ParentName!=p.Name?"   •   parent  "+p.ParentName:"")).Take(15));
    }
    static string NextStep(Attempt a, bool can){
        if(a.Result=="Closed"||a.Result=="Stopped")return "Done";
        if(a.Result=="Unavailable")return "Refresh to verify";
        if(a.Service!="")return a.Returned?"Started again on demand":a.Note;
        if(!can)return "Close in the app";
        string parent=a.Latest.Where(p=>p.ParentName!=""&&p.ParentName!=p.Name).Select(p=>p.ParentName).FirstOrDefault();
        if((a.Returned||a.Result=="New processes") && parent!=null)return "Parent  "+parent;
        if(a.Name=="EA"||a.Name=="Steam")return "Exit from tray, then see Services";
        return a.Returned?"Check tray or Services":"Exit from tray or select here";
    }


    internal void Render(){
        for(int i=0;i<tabs.Length;i++){
            tabs[i].BackColor=i==page?Mint:Surface; tabs[i].ForeColor=i==page?Back:Fore;
        }
        profile.Visible=page<=1;suggest.Visible=clear.Visible=page==0;
        multi.Visible=page==2||page==3;
        multi.Text=page==2?(justBackground?"Show all processes":"Background only"):(endSelection.Count>0?"Clear selection":"Select remaining");
        multi.Enabled=!busy && (page==2 || results.Any(a=>a.CanEnd && !Policy.Kept(a.Name,profile.SelectedIndex)));
        hint.Left=page==0?559:page==1?308:223;hint.Width=ClientSize.Width-hint.Left-26;
        hint.Text=new[]{"Checked apps will be asked to close. Click a row to change it.",
            "Select one optional service to stop once. Startup settings stay unchanged.",
            "Read-only, sorted by RAM. Hover for the file path and service names. Parent shows the process that started it, when available.",
            "Save work before force closing leftover apps. Hover for details. RK GameBoost never reopens apps."}[page];
        if(scan==null){primary.Enabled=false;status.Text="Scanning...";return;}
        ram.Text=scan.Mem.total==0?"RAM unavailable":String.Format("{0:0.0} GB available   /   {1:0.0} GB",scan.Mem.available/1073741824.0,scan.Mem.total/1073741824.0);
        table.SuspendLayout();
        try{
            if(page==0) {
                Columns("|Application|Processes|CPU|Working set|Selection",1,26,14,12,18,30);
                foreach(var g in scan.Groups()){
                    bool locked=Policy.Kept(g.Key,profile.SelectedIndex);
                    string why=locked?"Kept for game":!Policy.Apps[g.Key].End?"Normal close only":g.Any(p=>p.Window)?"Window open":"In background";
                    AddRow(locked?null:g.Key,Detail(g),locked?Mint:Muted,locked?"":Mark(selected.Contains(g.Key)),g.Key,g.Count(),CpuText(g),SizeMB(g.Sum(p=>p.Ram)),why);
                }
            } else if(page==1){
                Columns("|Service|Status|Startup|Host RAM|Action",1,31,14,16,16,23);
                foreach(var v in scan.Svcs.OrderByDescending(v=>Policy.Optional.ContainsKey(v.Key)).ThenBy(v=>v.Title)){
                    var block=Policy.ServiceBlock(v,scan,profile.SelectedIndex);
                    string tip=v.Key+"  /  "+v.Title+(v.Id>0?"   #"+v.Id:"");
                    var host=scan.Items.Find(i=>i.Id==v.Id&&v.Id>0);
                    string mem=host==null?"--":scan.Svcs.Count(z=>z.Id==v.Id)>1?"Shared":SizeMB(host.Ram);
                    bool allowed=block=="";
                    string name=v.Title;
                    if(Policy.Optional.ContainsKey(v.Key)){
                        var rule=Policy.Optional[v.Key];tip+="\n"+rule.Hint;name=rule.App+(rule.App=="EA"?" background service":rule.App=="Steam"?" client service":"");
                    }
                    AddRow(allowed?v.Key:null,tip,allowed?Mint:Muted,allowed?Mark(servicePick==v.Key):"",name,v.State,v.Mode,mem,allowed?"Stop once":block);
                }
            } else if(page==2){
                Columns("Process|PID|CPU|Working set|Parent|Type",25,10,10,16,20,19);
                var svc=scan.Svcs.Where(s=>s.Id>0).ToLookup(s=>s.Id);
                foreach(var p in scan.Items.OrderByDescending(z=>z.Ram)){
                    var services=svc[p.Id].Select(v=>v.Key).ToArray();
                    if(justBackground && (p.Session!=Policy.Session || p.Id==Policy.Self || p.Window || services.Length>0))continue;
                    string kind=services.Length>0?"Service host":p.Id==Policy.Self?"This app":p.App!=""?p.App:p.Session<=0?"System / restricted":p.Session!=Policy.Session?"Other session":p.Path.StartsWith(Policy.Win,StringComparison.OrdinalIgnoreCase)?"Windows / protected":p.Window?"Open / view only":"Background / view only";
                    string tip=(p.Path==""?p.Name:p.Path)+(services.Length==0?"":"\n"+String.Join(", ",services));
                    AddRow(null,tip,p.App!=""?Mint:Muted,p.Name,p.Id,CpuText(new[]{p}),SizeMB(p.Ram),p.ParentName!=""?p.ParentName:"--",kind);
                }
            }else{
                Columns("|Application / service|Outcome|Remaining|Next step",1,25,22,17,36);
                foreach(var a in results){
                    bool can=a.CanEnd && !Policy.Kept(a.Name,profile.SelectedIndex);
                    bool done=a.Result=="Closed"||a.Result=="Stopped";
                    string advice=!done && Policy.Kept(a.Name,profile.SelectedIndex)?"Kept for game":NextStep(a,can);
                    AddRow(can?a.Name:null,a.Note+"\n"+Detail(a.Latest),done?Mint:Amber,can?Mark(endSelection.Contains(a.Name)):"",a.Name,a.Result,
                        a.Latest.Count>0?SizeMB(a.Latest.Sum(p=>p.Ram)):"--",advice);
                }
            }
            table.ClearSelection();
        }finally{table.ResumeLayout();}
        UpdateFooter();
    }
    internal void UpdateFooter(){
        if(scan==null)return;
        int n=selected.Count;
        string when="Scanned "+scan.Time.ToString("HH:mm:ss");
        primary.Visible=page!=2;primary.BackColor=Mint;
        if(page==0){
            summary.Text=!scan.Groups().Any()?"No supported apps found. All processes shows the full visible list.":
                n+" selected   /   "+Quantity(scan.Groups().Count(),"app","apps")+"    •    "+scan.Items.Count+" visible processes";
            primary.Text="Close selected ("+n+")";primary.Enabled=n>0&&!busy;
            status.Text=when+"   •   Working sets may include memory shared by several apps.";
        } else if(page==1) {
            summary.Text=scan.ServiceOK?scan.Svcs.Count(s=>s.State=="Running")+" running services    •    "+scan.Svcs.Count(s=>Policy.ServiceBlock(s,scan,profile.SelectedIndex)=="")+" eligible to stop":"Windows did not allow service enumeration.";
            status.Text="Windows may request administrator approval. Services can restart on demand.";
            primary.Text="Stop once";primary.Enabled=servicePick!=""&&!busy;
        } else if(page==2) {
            summary.Text=(justBackground?table.Rows.Count+" background processes in your session":scan.Items.Count+" visible processes")+"    •    "+when;
            status.Text="CPU is sampled briefly. Blank details mean access was limited.";
        }else{
            long diff=before>=0 && scan.Mem.total>0?((long)scan.Mem.available-before)/1048576:0;
            summary.Text=results.Count==0?"No cleanup run yet. Choose a profile under Apps.":results.Count(a=>a.Result=="Closed"||a.Result=="Stopped")+" of "+results.Count+" closed or stopped"+
                (before>=0 && scan.Mem.total>0?"    •    Available RAM change  "+diff.ToString("+#,0;-#,0;0")+" MB":"");
            status.Text=timer.Enabled?"Checking for restarts for about 15 seconds. Exit cancels further checks.":"Exit RK GameBoost and open your game manually. Refresh to check again.";
            primary.Text="Force close ("+endSelection.Count+")";primary.BackColor=Amber;primary.Enabled=endSelection.Count>0&&!busy;
            multi.Text=endSelection.Count>0?"Clear selection":"Select remaining";
        }
    }
    internal void Bind(Snapshot s){
        scan=s;
        if(initial){initial=false;PickSuggested();}
        selected.RemoveWhere(k=>!s.Items.Any(i=>i.App==k)||Policy.Kept(k,profile.SelectedIndex));
        if(!s.Svcs.Any(z=>z.Key==servicePick && Policy.ServiceBlock(z,s,profile.SelectedIndex)==""))servicePick="";
        foreach(var a in results)a.Update(s);
        endSelection.RemoveWhere(k=>!results.Any(a=>a.Name==k&&a.CanEnd&&!Policy.Kept(k,profile.SelectedIndex)));
        Render();
    }
    void SetBusy(bool on){
        busy=on;profile.Enabled=rescan.Enabled=suggest.Enabled=clear.Enabled=!on;
        multi.Enabled=!on && (page==2 || results.Any(a=>a.CanEnd && !Policy.Kept(a.Name,profile.SelectedIndex)));
        foreach(var b in tabs)b.Enabled=!on;
        finish.Enabled=!on || !doing;
        if(on){primary.Enabled=false;rescan.Text="Scanning...";}else{rescan.Text="Refresh";UpdateFooter();}
    }
    bool doing=false;
    async Task RefreshData(){
        if(busy||TestOnly||IsDisposed)return;
        SetBusy(true);
        try{var fresh=await Task.Run(()=>Snapshot.Take());if(!IsDisposed)Bind(fresh);}
        catch(Exception ex){if(!IsDisposed){timer.Stop();MessageBox.Show(this,"The scan could not finish.\n"+ex.Message,"RK GameBoost");}}
        finally{if(!IsDisposed)SetBusy(false);}
    }
    internal List<Attempt> Plan(){
        var jobs=new List<Attempt>();
        if(scan==null)return jobs;
        if(page==1){
            var v=scan.Svcs.Find(z=>z.Key==servicePick && Policy.ServiceBlock(z,scan,profile.SelectedIndex)=="");
            if(v!=null)jobs.Add(new Attempt{Name=Policy.Optional[v.Key].App+" service",Service=v.Key,Original=scan.Items.Where(z=>z.Id==v.Id).ToList()});
        }else if(page==0 || page==3){
            foreach(var g in scan.Groups()){
                if(Policy.Kept(g.Key,profile.SelectedIndex))continue;
                if(page==0 && selected.Contains(g.Key) || page==3 && endSelection.Contains(g.Key) && results.Any(a=>a.Name==g.Key && a.CanEnd))
                    jobs.Add(new Attempt{Name=g.Key,Original=g.ToList()});
            }
        }
        return jobs;
    }
    async Task ApplyChoice(){
        if(busy||TestOnly)return;
        var jobs=Plan();if(jobs.Count==0)return;
        int mode=page,keep=profile.SelectedIndex;
        bool wasWatching=timer.Enabled;timer.Stop();
        string list=String.Join(", ",jobs.Select(a=>a.Name));
        string text=mode==1?"Stop "+jobs[0].Service+" once?\n\n"+Policy.Optional[jobs[0].Service].Hint+
            "\n\nFinish games, updates and downloads first. Windows may ask to run Service Controller. No startup type is changed.":
            mode==3?"Force close these app groups?\n\n"+list+"\n\nAll listed instances will be ended immediately. Unsaved work can be lost and downloads or calls may be interrupted.":
            "Ask these apps to close?\n\n"+list+"\n\nSave your work and finish downloads first. Close any game that uses these launchers. Background apps may remain open.";
        if(MessageBox.Show(this,text,"RK GameBoost   /   Review selection",MessageBoxButtons.YesNo,
            mode==0?MessageBoxIcon.Question:MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
            if(wasWatching&&DateTime.UtcNow<until)timer.Start();return;
        }
        doing=true;SetBusy(true);
        before=scan.Mem.total>0?(long)Native.Memory().available:-1;
        status.Text=mode==1?"Requesting a one-time service stop...":"Sending exit requests...";
        try{
            await Task.Run(delegate{
                if(mode==1)Actions.StopOne(jobs[0],keep);
                else Actions.CloseApps(jobs,keep,mode==3);
            });
            await Task.Delay(900);
            var after=await Task.Run(()=>Snapshot.Take());
            if(IsDisposed)return;
            if(mode==3){results.RemoveAll(a=>jobs.Any(j=>j.Name==a.Name));results.AddRange(jobs);}
            else results=jobs;
            page=3;servicePick="";endSelection.Clear();selected.Clear();
            until=DateTime.UtcNow.AddSeconds(15);timer.Start();Bind(after);
        }catch(Exception ex){if(!IsDisposed)MessageBox.Show(this,"The request could not be verified. Refresh the list.\n"+ex.Message,"RK GameBoost");}
        finally{doing=false;if(!IsDisposed)SetBusy(false);}
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(doing && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;
        base.OnFormClosing(e);
    }
}
internal static class Program {
    [STAThread] static void Main(){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
}

