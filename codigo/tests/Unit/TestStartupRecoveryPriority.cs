using System;using System.IO;using RepairApp;
class TestStartupRecoveryPriority {
 static int Main(){int passed=0,failed=0;Action<bool,string> check=delegate(bool ok,string name){Console.WriteLine((ok?"OK: ":"FAIL: ")+name);if(ok)passed++;else failed++;};
 Func<bool> yes=delegate{return true;},no=delegate{return false;};
 string order="";StartupPolicy.InspectBeforeProfile(delegate{order+="J";},no,no,delegate{order+="P";});check(order=="JP","journal inspected before profile");
 bool journal=false,profile=false;Exception error=null;try{StartupPolicy.InspectBeforeProfile(delegate{journal=true;},yes,no,delegate{profile=true;throw new InvalidDataException("bad profile");});}catch(Exception ex){error=ex;}check(journal&&!profile&&error==null,"pending recovery survives corrupt profile");
 profile=false;error=null;try{StartupPolicy.InspectBeforeProfile(delegate{throw new IOException("journal failure");},no,no,delegate{profile=true;});}catch(Exception ex){error=ex;}check(error is IOException&&!profile,"journal failure blocks profile and operation");
 error=null;try{StartupPolicy.InspectBeforeProfile(delegate{},no,no,delegate{throw new InvalidDataException("bad profile");});}catch(Exception ex){error=ex;}check(error is InvalidDataException,"invalid profile blocks new operation without pending recovery");
 profile=false;StartupPolicy.InspectBeforeProfile(delegate{},yes,no,delegate{profile=true;});check(!profile,"confirmed recovery skips optional session profile");
 Exception returned=null;error=null;try{returned=StartupPolicy.InspectBeforeProfile(delegate{},no,yes,delegate{throw new InvalidDataException("bad profile");});}catch(Exception ex){error=ex;}check(error==null&&returned is InvalidDataException,"corrupt profile does not hide a journal that needs admin inspection");

 // Full hand-off: a journal file left by a completed operation must not replace the saved profile with defaults.
 string root=Path.Combine(Path.GetTempPath(),"BK400_Profile_"+Guid.NewGuid().ToString("N"));
 try{
  string path=Path.Combine(root,"profile.json");new SerialProfile{Name="Manual",Baud=9600,DataBits=7,Parity=2,Seconds=45}.Save(path);
  var current=new SerialProfile();returned=StartupPolicy.InspectBeforeProfile(delegate{},no,yes,delegate{current=SerialProfile.Load(path);});
  check(returned==null&&current.Baud==9600&&current.DataBits==7,"saved profile is loaded when an unreadable journal exists");
  string args=StartupPolicy.ElevationArguments("COM3",false,"read",current);string marker=" --profile=";int at=args.IndexOf(marker,StringComparison.Ordinal);
  var received=SerialProfile.Decode(args.Substring(at+marker.Length));
  check(args.StartsWith("--port=COM3 --action=read ",StringComparison.Ordinal)&&received.Baud==9600&&received.DataBits==7&&received.Parity==2&&received.Seconds==45,"elevated instance receives the saved profile, port and action");
  check(StartupPolicy.ElevationArguments("COM3",false,"full",current).Contains("--action=full "),"cycle intent is preserved");
  check(StartupPolicy.ElevationArguments("COM3",true,"full",current).Contains("--action=restore "),"restore intent has priority over cycle");
  string invalid=StartupPolicy.ElevationArguments("COM3",false,"full",null);check(invalid=="--port=COM3 --action=restore"&&!StartupPolicy.AutoRun(false,"restore",false),"invalid profile never starts a cycle or read with defaults");
 }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
 Console.WriteLine("RESULT: "+passed+" passed; "+failed+" failed; no COM or production journal accessed.");return failed==0?0:1; }
}
