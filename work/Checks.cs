using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
namespace RKGameBoost {
class Check {
    static void Assert(bool ok,string msg){if(!ok)throw new Exception("FAIL "+msg);Console.WriteLine("PASS "+msg);}
    static Item Fake(string name,string path,int pid,int mem,bool w=true){
        var p=new Item{Name=name,Path=path,Id=pid,Start=88480+pid,Session=Policy.Session,Ram=mem*1048576L,Window=w,Cpu=pid%8/10.0};
        p.App=Policy.Match(p);return p;
    }
    static void Draw(MainForm f,string file) {
        f.PerformLayout();f.Refresh();
        using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save("work\\"+file+".png");}
    }
    [STAThread] static int Main() {
      try {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Console.WriteLine("Test context session "+Policy.Session);
        if(Policy.Session<=0)Policy.Session=1;
        var s=new Snapshot(); s.ServiceOK=true;s.Time=DateTime.Now;s.Mem.total=(ulong)(7.7*1073741824.0);s.Mem.available=(ulong)(2.78*1073741824.0);
        Item chat=Fake("ChatGPT",@"C:\Program Files\WindowsApps\OpenAI.ChatGPT_81\app\ChatGPT.exe",200,710);
        Item ea=Fake("EADesktop",@"C:\Program Files\Electronic Arts\EA Desktop\EA Desktop\EADesktop.exe",201,160,false);
        Item steam=Fake("steam",@"C:\Program Files (x86)\Steam\steam.exe",202,25,false);
        s.Items.AddRange(new[]{chat,ea,steam,Fake("steamwebhelper",@"C:\Program Files (x86)\Steam\bin\cef\cef.win7x64\steamwebhelper.exe",209,44,false),
            Fake("brave",@"C:\Program Files\BraveSoftware\Brave-Browser\Application\brave.exe",210,310),
            Fake("WINWORD",@"C:\Program Files\Microsoft Office\root\Office16\WINWORD.EXE",203,80),
            Fake("obs64",@"C:\Program Files\obs-studio\bin\64bit\obs64.exe",204,132),
            Fake("Discord",@"C:\Users\Me\AppData\Local\Discord\app-1.0\Discord.exe",205,81),
            Fake("msedgewebview2",@"C:\Program Files (x86)\Microsoft\EdgeWebView\Application\msedgewebview2.exe",206,10,false),
            Fake("HD-Player",@"C:\Program Files\BlueStacks_nxt\HD-Player.exe",207,1010),
            Fake("explorer",@"C:\Windows\explorer.exe",208,99)});
        var sv=new Svc{Key="EABackgroundService",Title="EABackgroundService",Id=330,State="Running",Stoppable=true,Mode="Manual"};
        s.Svcs.Add(sv);s.Items.Add(new Item{Id=330,Session=0,Path=Policy.Optional[sv.Key].Exe,Name=sv.Key});
        int k=340;
        foreach(var e in Policy.Optional.Where(q=>q.Key!=sv.Key)){
            k++;
            s.Svcs.Add(new Svc{Key=e.Key,Title=e.Key,Id=k,State="Running",Mode=e.Value.App=="Steam"?"Manual":"Automatic",Stoppable=true});
            s.Items.Add(new Item{Id=k,Session=0,Path=e.Value.Exe,Name=Path.GetFileNameWithoutExtension(e.Value.Exe)});
        }
        s.Svcs.Add(new Svc{Key="Audiosrv",Title="Windows Audio",Id=445,State="Running",Stoppable=true,Mode="Automatic"});
        s.Svcs.Add(new Svc{Key="Display",Title="Intel Display Service",Id=446,State="Running",Stoppable=true,Mode="Automatic"});
        Assert(chat.App=="ChatGPT"&&steam.App=="Steam"&&ea.App=="EA","verified app recognition");
        Assert(Policy.Match(Fake("steam",@"C:\Windows\steam.exe",360,10))=="","Windows paths excluded");
        Assert(Policy.Match(Fake("steam",@"C:\tmp\steam.exe",361,10))=="","unknown installation excluded");
        var other=Fake("steam",steam.Path,362,50);other.Session=0;Assert(Policy.Match(other)=="","session zero excluded");
        other.Session=Policy.Session+1;Assert(Policy.Match(other)=="","other logins excluded");
        var old=Fake("steam",steam.Path,202,25);old.Start++;Assert(!steam.Same(old),"reused PID rejected");
        Assert(s.Items.Where(p=>p.Name=="HD-Player"||p.Name=="explorer"||p.Name=="msedgewebview2").All(p=>p.App==""),"games, Explorer and shared WebView excluded");
        Item phone=Fake("PhoneExperienceHost",@"C:\Program Files\WindowsApps\Microsoft.YourPhone_1.0_x64__8wekyb3d8bbwe\PhoneExperienceHost.exe",450,55,false);
        Item photos=Fake("Microsoft.Photos",@"C:\Program Files\WindowsApps\Microsoft.Windows.Photos_1.0_x64__8wekyb3d8bbwe\Microsoft.Photos.exe",451,88);
        Item xbox=Fake("XboxPcApp",@"C:\Program Files\WindowsApps\Microsoft.GamingApp_1.0_x64__8wekyb3d8bbwe\XboxPcApp.exe",452,120);
        Item copilot=Fake("Copilot",@"C:\Program Files\WindowsApps\Microsoft.Copilot_1.0_x64__8wekyb3d8bbwe\Copilot.exe",453,45);
        Item store=Fake("WinStore.App",@"C:\Program Files\WindowsApps\Microsoft.WindowsStore_1.0_x64__8wekyb3d8bbwe\WinStore.App.exe",454,70);
        Assert(phone.App=="Phone Link"&&photos.App=="Photos"&&copilot.App=="Microsoft Copilot","Microsoft package recognition");
        Assert(Policy.Kept(xbox.App,10)&&Policy.Kept(store.App,10)&&!Policy.Kept(xbox.App,1),"Xbox and Store protected by game profile");
        Assert(Fake("msedgewebview2",@"C:\Program Files\WindowsApps\Microsoft.Copilot_1.0_x64__8wekyb3d8bbwe\msedgewebview2.exe",455,80).App=="","shared runtime excluded inside optional package");
        Assert(Fake("WidgetService",@"C:\Program Files\WindowsApps\MicrosoftWindows.Client.WebExperience_1.0_x64__8wekyb3d8bbwe\WidgetService.exe",456,60).App=="","widget system helper protected");
        Assert(Fake("SearchHost",@"C:\Windows\SystemApps\MicrosoftWindows.Client.CBS\SearchHost.exe",457,80).App=="","Windows Search protected");
        Assert(Fake("OfficeClickToRun",@"C:\Program Files\Common Files\Microsoft Shared\ClickToRun\OfficeClickToRun.exe",458,40).App=="","Office service protected");
        Assert(Fake("GameBarPresenceWriter",@"C:\Windows\System32\GameBarPresenceWriter.exe",459,15).App=="","Game Bar system host protected");
        Assert(Fake("Unknown", @"C:\Program Files\WindowsApps\Example.Unknown_1.0_x64__abc\Unknown.exe",460,200).App=="","unknown package view only");
        Assert(!Policy.Apps["Photos"].End && !Policy.Apps["OneDrive"].End && !Policy.Apps["Notepad"].End,"photos, documents and sync force-close protected");
        Assert(Policy.ServiceBlock(s.Svcs.Last(),s,1)=="View only","unlisted services locked");
        Assert(Policy.ServiceBlock(sv,s,1)=="Exit EA first","client prevents service stop");
        Assert(Policy.ServiceBlock(sv,s,2)=="Kept for game","launcher profile also protects service");
        Assert(!Policy.Apps["Word"].End&&!Policy.Apps["OBS Studio"].End,"document and recording force-close blocked");
        var a=new Attempt{Name="ChatGPT",Original=new List<Item>{chat}};
        a.Update(s);Assert(a.Result=="Still open","process survival detected");
        s.Items.Remove(chat);a.Update(s);Assert(a.Result=="Closed","exit detected");
        s.Items.Add(chat);a.Update(s);Assert(a.Result=="Reappeared","reappearance detected");
        var b=new Attempt{Name="EA",Original=new List<Item>{ea}};b.Update(s);
        using(var f=new MainForm(true)){
            f.Bind(s);f.CreateControl();f.Show();Application.DoEvents();
            var choices=f.Plan().Select(v=>v.Name).ToList();
            Assert(choices.Count==2&&choices.Contains("ChatGPT")&&choices.Contains("Brave"),"default excludes work, calls, OBS and launchers");
            f.Choose(1);Assert(f.Plan().Count==4,"standalone preset groups Steam helpers");
            Draw(f,"apps");f.Choose(2);Assert(!f.Plan().Any(j=>j.Name=="EA" || j.Name=="Steam"),"A Way Out profile locks both launchers");
            f.Choose(3);Assert(f.Plan().Any(j=>j.Name=="EA")&&!f.Plan().Any(j=>j.Name=="Steam"),"Steam-only profile");
            f.Choose(1);f.Switch(1);Draw(f,"services");Assert(f.Plan().Count==0,"no service selected automatically");
            f.Switch(2);Draw(f,"all");Assert(f.Plan().Count==0,"all process list read only");
            f.results.Add(a);f.results.Add(b);f.Switch(3);Draw(f,"results");
            f.Toggle(0);f.Toggle(1);Assert(f.Plan().Count==2,"batch force close plan for reviewed apps");
            f.Choose(2);Assert(f.Plan().Count==0,"profile clears force selection");
            f.ClientSize=new Size(835,520);f.Switch(0);Draw(f,"small");
            s.Items.AddRange(new[]{phone,photos,xbox,copilot,store});
            f.Bind(s); f.Choose(10); f.PickAll(true);
            var ms=f.Plan().Select(j=>j.Name).ToList();
            Assert(ms.Contains("Phone Link")&&ms.Contains("Photos")&&ms.Contains("Microsoft Copilot")&&ms.Contains("Word")&&!ms.Contains("Xbox")&&!ms.Contains("Microsoft Store")&&!ms.Contains("ChatGPT"),"Microsoft-only batch respects Xbox profile");
            f.Choose(1); f.PickAll(false);
            Assert(f.Plan().Any(j=>j.Name=="Xbox")&&f.Plan().Any(j=>j.Name=="ChatGPT")&&f.Plan().Any(j=>j.Name=="Photos"),"all eligible selection covers Microsoft and third party");
            f.ClientSize=new Size(984,606);f.Render();Draw(f,"expanded");
            f.Bind(new Snapshot());Assert(f.Plan().Count==0,"empty scan closes nothing");
            f.Close();
        }
        s.Items.Remove(ea);Assert(Policy.ServiceBlock(sv,s,1)=="","inactive client allows verified optional service");
        s.Items.First(p=>p.Id==330).Path="";
        Assert(Policy.ServiceBlock(sv,s,1)!="","unverifiable service path blocked");
        sv.RegisteredExe=Policy.Optional[sv.Key].Exe;
        Assert(Policy.ServiceBlock(sv,s,1)=="","SCM PID, process name and registered path match");
        s.Items.First(p=>p.Id==330).Name="different";
        Assert(Policy.ServiceBlock(sv,s,1)!="","mismatched service process name blocked");
        s.Items.First(p=>p.Id==330).Name="EABackgroundService";
        sv.Id=0;Assert(Policy.ServiceBlock(sv,s,1)!="","service PID required");
        Snapshot real=Snapshot.Take();Console.WriteLine("Restricted test host reported "+real.Items.Count+" processes, service access "+real.ServiceOK);
        Console.WriteLine("ALL CHECKS PASSED");return 0;
      }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
}
