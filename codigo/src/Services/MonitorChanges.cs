using System;using System.Collections.Generic;
namespace RepairApp {
 internal sealed class MonitorChanges {
  string previous;readonly Queue<string> recent=new Queue<string>();
  internal bool Observe(string snapshot,DateTime utc){
   if(snapshot==previous)return false;bool initial=previous==null;previous=snapshot;
   recent.Enqueue(utc.ToString("o")+" | "+(initial?"Primeira consulta PnP":"Mudança no estado/inventário PnP")+"; recepção de peso não testada.");while(recent.Count>10)recent.Dequeue();return true;
  }
  internal string Summary {get{return string.Join(Environment.NewLine,recent.ToArray());}}
 }
}
