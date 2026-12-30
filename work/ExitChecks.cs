using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
namespace RKGameBoost {
class Fixture {
  [STAThread] static int Main(string[] args) {
    if(args.Length==1&&args[0]=="--fixture") {
        var window=new Form{Text="RK GameBoost check",Width=120,Height=50,Opacity=0.01,StartPosition=FormStartPosition.Manual,Left=-1600,Top=-1000};
        var timeout=new System.Windows.Forms.Timer{Interval=11000};
        timeout.Tick+=delegate{window.Close();};
        timeout.Start();Application.Run(window);return 0;
    }
    // The test executable works only on its own temporary, self-expiring child windows.
    var path=Application.ExecutablePath;
    string baseName=Path.GetFileNameWithoutExtension(path);
    string folder=Path.GetDirectoryName(path)+@"\";
    var r=new Rule("RK GameBoost test window",folder,false,false,true);
    Policy.Apps.Add(r.Name,r);Policy.Names.Add(baseName,r);
    foreach(bool force in new[]{false,true}){
       using(var p=Process.Start(new ProcessStartInfo(path,"--fixture"){UseShellExecute=false})){
          try {p.WaitForInputIdle(3000);} catch(InvalidOperationException) {}
          Item a=null;
          for(int k=0;k<28;k++){p.Refresh();a=Snapshot.Read(p,true);if(a.Window)break;Thread.Sleep(80);}
          if(a.App!=r.Name || a.Id!=p.Id || !String.Equals(a.Path,path,StringComparison.OrdinalIgnoreCase))throw new Exception("Test target did not verify");
          var job=new Attempt{Name=r.Name,Original=new List<Item>{a}};
          var plan=new List<Attempt>{job};
          long born=a.Start;
          a.Start++;
          Actions.CloseApps(plan,0,force);
          if(p.WaitForExit(150))throw new Exception("An identity mismatch was not skipped");
          a.Start=born;
          Actions.CloseApps(plan,0,force);
          if(!p.WaitForExit(3500))throw new Exception("Test window did not exit. "+job.Note);
          Console.WriteLine("PASS isolated "+(force?"forced":"normal")+" exit including a changed identity check");
       }
    }
    return 0;
  }
}
}
