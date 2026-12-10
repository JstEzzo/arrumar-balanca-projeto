using System;using System.Text;
namespace RepairApp {
 internal enum EvidenceState {NotChecked,Confirmed,NotConfirmed}
 internal sealed class ConnectionEvidence {
  internal readonly EvidenceState PortFound,SessionOpened,LocalWeight,RedirectionConfigured;
  // No remote probe or FC API is validated in this product. Local observations cannot populate these stages.
  internal readonly EvidenceState RemotePort=EvidenceState.NotChecked,VmWeight=EvidenceState.NotChecked,FcWeight=EvidenceState.NotChecked;
  ConnectionEvidence(EvidenceState port,EvidenceState session,EvidenceState weight,EvidenceState redirect){PortFound=port;SessionOpened=session;LocalWeight=weight;RedirectionConfigured=redirect;}
  internal static ConnectionEvidence Local(bool port,bool session,bool weight){if(session&&!port||weight&&!session)throw new ArgumentException("Evidências locais inconsistentes.");return new ConnectionEvidence(port?EvidenceState.Confirmed:EvidenceState.NotConfirmed,session?EvidenceState.Confirmed:EvidenceState.NotChecked,weight?EvidenceState.Confirmed:EvidenceState.NotChecked,EvidenceState.NotChecked);}
  internal static ConnectionEvidence ConfiguredFile(bool? enabled){return new ConnectionEvidence(EvidenceState.NotChecked,EvidenceState.NotChecked,EvidenceState.NotChecked,enabled.HasValue?(enabled.Value?EvidenceState.Confirmed:EvidenceState.NotConfirmed):EvidenceState.NotChecked);}
  internal bool FullFcRecovery {get{return FcWeight==EvidenceState.Confirmed;}}
  static string Text(EvidenceState state){return state==EvidenceState.Confirmed?"Confirmado":state==EvidenceState.NotConfirmed?"Não confirmado":"Não verificado";}
  internal string Describe(){var b=new StringBuilder();b.AppendLine("CADEIA DE EVIDÊNCIAS — etapas independentes");b.AppendLine("1. Porta identificada no Windows: "+Text(PortFound));b.AppendLine("2. Sessão local aberta: "+Text(SessionOpened));b.AppendLine("3. Fluxo local compatível com peso: "+Text(LocalWeight));b.AppendLine("4. Redirecionamento RDP configurado: "+Text(RedirectionConfigured));b.AppendLine("5. Porta remota disponível: "+Text(RemotePort));b.AppendLine("6. Peso dentro da VM: "+Text(VmWeight));b.AppendLine("7. Peso no Fórmula Certa: "+Text(FcWeight));b.AppendLine("Identidade física da balança e estabilidade metrológica não são comprovadas por texto serial.");return b.ToString();}
 }
}
