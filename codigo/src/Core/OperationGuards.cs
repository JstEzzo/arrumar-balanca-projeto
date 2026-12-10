using System;
namespace RepairApp {
 public static class RestorationGuard {
  public static void Attempt(Action restore,Action preserve) {
   try {restore();}catch{preserve();throw;}
  }
 }
 public static class ClosePolicy {
  public static bool RequiresWarning(bool unconfirmed,bool hasSnapshot){return unconfirmed||hasSnapshot;}
 }
 public sealed class PortActionState {
  public bool Known,CanRead,CanRecover,CanEnable,Disabled,RestartPending;
  public static PortActionState Evaluate(int count,int mappings,int problem,bool started,bool pending,bool aliasMatches,bool rdp,bool configurationUnconfirmed) {
   bool identity=count==1&&mappings>=0&&mappings<=1;
   bool active=identity&&mappings==1&&problem==0&&started&&aliasMatches&&!rdp;
   return new PortActionState {Known=identity,Disabled=count==1&&problem==22,RestartPending=pending,
    CanRead=active&&!configurationUnconfirmed,CanRecover=active&&!pending&&!configurationUnconfirmed,
    CanEnable=identity&&problem==22&&!pending&&!rdp};
  }
 }
}
