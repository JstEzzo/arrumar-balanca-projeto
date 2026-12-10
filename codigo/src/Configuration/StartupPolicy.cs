using System;
namespace RepairApp {
 internal enum OperationPlan {Operate,Restore,NoPending,ReviewPending}
 internal static class StartupPolicy {
  // Without elevation the journal can only be detected, and a completed one stays on disk.
  // The saved profile is still loaded then; if it is invalid, the failure is returned
  // instead of thrown so a possible pending recovery remains reachable.
  internal static Exception InspectBeforeProfile(Action inspectJournal,Func<bool> recoveryPending,Func<bool> adminInspection,Action loadProfile){
   inspectJournal();if(recoveryPending())return null;
   try{loadProfile();return null;}catch(Exception ex){if(ErrorDetails.IsFatal(ex)||!adminInspection())throw;return ex;}
  }
  // A null profile means it could not be read: only journal review is requested, never a new operation with defaults.
  internal static string ElevationArguments(string port,bool restore,string action,SerialProfile profile){
   string args="--port="+port+" --action="+(restore||profile==null?"restore":action);
   return profile==null?args:args+" --profile="+Convert.ToBase64String(JsonCodec.Serialize(profile));
  }
  // Same request, marked so a refused or ineffective elevation is never repeated by itself.
  internal static string Elevated(string[] args){return string.Join(" ",System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(args,a=>a.IndexOf('"')<0&&!a.EndsWith("\\")),a=>"\""+a+"\"")))+" --elevated";}
  internal static OperationPlan Plan(bool restoreRequested,bool pending){return restoreRequested?(pending?OperationPlan.Restore:OperationPlan.NoPending):(pending?OperationPlan.ReviewPending:OperationPlan.Operate);}
  internal static bool SamePending(string expected,string actual){return !string.IsNullOrEmpty(expected)&&string.Equals(expected,actual,StringComparison.Ordinal);}
  internal static int Mode(string action,int current){return action=="full"?0:action=="read"?1:action=="auto"?2:current;}
  internal static bool AutoRun(bool demo,string action,bool pending){return !demo&&!pending&&(action=="full"||action=="read"||action=="auto");}
  // Opened by the person: permission is asked, but nothing runs until INICIAR.
  internal static bool NeedsPermission(bool demo,string action){return !demo&&(action==null||AutoRun(demo,action,false));}
  internal static string Action(int mode){return mode==0?"full":mode==1?"read":"auto";}
  internal static bool ValidAction(string action){return action==null||action=="auto"||action=="full"||action=="read"||action=="restore";}
 }
}
