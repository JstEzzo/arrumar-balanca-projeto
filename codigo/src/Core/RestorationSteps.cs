using System;using System.Collections.ObjectModel;using System.Linq;
namespace RepairApp {
 internal sealed class RestorationStepsFailure:Exception {
  internal readonly ReadOnlyCollection<Exception> Failures;internal readonly ReadOnlyCollection<string> Stages;
  internal RestorationStepsFailure(System.Collections.Generic.List<Exception> failures,System.Collections.Generic.List<string> stages):base("Restauração incompleta: "+string.Join(" | ",System.Linq.Enumerable.Range(0,failures.Count).Select(i=>stages[i]+": "+failures[i].Message).ToArray()),failures[0]){Failures=new System.Collections.Generic.List<Exception>(failures).AsReadOnly();Stages=new System.Collections.Generic.List<string>(stages).AsReadOnly();}
 }
 internal static class RestorationSteps {
  internal static void Run(Action state,Action times,Action verifyState,Action verifyTimes){
   var actions=new[]{state,times,verifyState,verifyTimes};foreach(var action in actions)if(action==null)throw new ArgumentNullException("Etapa de restauração ausente.");
   var names=new[]{"Restaurar DCB","Restaurar timeouts","Conferir DCB","Conferir timeouts"};var failures=new System.Collections.Generic.List<Exception>();var stages=new System.Collections.Generic.List<string>();
   for(int i=0;i<actions.Length;i++)try{actions[i]();}catch(Exception ex){if(ex is OutcomeUnknownException||ErrorDetails.IsFatal(ex))throw;failures.Add(ex);stages.Add(names[i]);}
   if(failures.Count>0)throw new RestorationStepsFailure(failures,stages);
  }
 }
}
