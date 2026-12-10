namespace RepairApp {
 internal sealed class LocalWeightAssessment {
  internal readonly bool HasProtocolFrames,Continuous,ConsistentUnits,CompatibleFlow;
  internal LocalWeightAssessment(int frames,bool mixed,string unit,ReceptionQuality quality,double elapsed,bool restored,bool cancelled,string error){
   HasProtocolFrames=frames>0;ConsistentUnits=!mixed&&(unit=="g"||unit=="mg"||unit=="kg");Continuous=quality!=null&&quality.Continuous(elapsed);
   CompatibleFlow=restored&&!cancelled&&string.IsNullOrEmpty(error)&&frames>=3&&ConsistentUnits&&Continuous;
  }
  internal string Description {get{return (CompatibleFlow?"Fluxo local compatível com peso":"Fluxo local não confirmado")+". Identidade física não comprovada; estado de estabilidade do protocolo e recebimento no FC não verificados.";}}
 }
}
