using System;using System.Collections.Generic;using System.Globalization;using System.Linq;using System.Text;
namespace RepairApp {
 // What the Fórmula Certa scale module expects, learned on 07/12/2026 with the fake scale and its configuration screen.
 // Everything here only explains or warns: nothing opens, changes or sends anything.
 internal static class FcGuide {
  // "Configuração da Porta Serial inválida… Error accessing specified device (Error: N)": N is the Windows code.
  internal static string ExplainError(int code){
   switch(code){
    case 2:case 3:return "Error "+code+" — a porta NÃO EXISTE no computador em que o Fórmula Certa está aberto. Na conexão remota, a causa mais comum é a opção Portas desativada no arquivo .rdp (redirectcomports:i:1) ou desmarcada na tela de recursos ao conectar. Feche a conexão, abra-a novamente com Portas marcado e repita o teste.";
    case 5:return "Error 5 — ACESSO NEGADO. O Windows recusou o acesso à porta por permissão ou por proteção (antivírus). Não indica falta de balança. Verifique com a equipe de TI.";
    case 32:return "Error 32 — a porta JÁ ESTÁ ABERTA por outro programa, DENTRO DO SERVIDOR. Ocorre quando a comunicação com a balança é interrompida por um instante e o FC mantém a porta presa. Desligar e ligar a COM deste computador NÃO resolve. Siga esta ordem: botão Reconectar da tela de pesagem; fechar e abrir a tela da balança; fechar o FC; por último, fechar e abrir a conexão remota com Portas marcado.";
    case 31:case 1167:case 22:return "Error "+code+" — o dispositivo da porta FOI DESCONECTADO OU APRESENTOU FALHA (comum em adaptador USB). Verifique o cabo, o adaptador e se a porta aparece no Gerenciador de Dispositivos. Nesse caso, o Arrumar Balança pode ajudar.";
    case 121:case 1460:return "Error "+code+" — a porta excedeu o tempo de resposta. Verifique o cabo e se a balança está ligada; depois repita o teste.";
    default:return "Error "+code+" — código do Windows sem explicação específica neste guia. Anote o número e use o diagnóstico completo.";
   }
  }
  internal const string ErrorTable="COMO LER O ERRO DO FÓRMULA CERTA — \"Configuração da Porta Serial inválida… Error accessing specified device (Error: N)\"";
  internal static string Table(){var b=new StringBuilder();b.AppendLine(ErrorTable);foreach(int c in new[]{2,5,32,1167})b.AppendLine("  "+ExplainError(c));return b.ToString();}

  internal const string TaraNote="TARA PELO FÓRMULA CERTA: com \"Tipo de Envio = Padrão\" e \"Comando para Tara = T\", o FC envia só a letra T, sem Enter (CR LF). Segundo o manual Gehaka, a BK400 executa a tara com Z seguido de Enter, e o T altera a função. A tara pelo FC pode não ter efeito ou mudar o modo da balança. Use a tecla de tara da própria balança até que isso seja testado.";
  internal const string ServerHint="A balança está se comunicando com este computador. Se o Fórmula Certa não mostrar o peso: com Error 2, marque Portas ao abrir a conexão remota; com Error 32, a porta está presa no servidor — use Reconectar no FC ou feche e abra a tela da balança. Não é necessário desligar e ligar a porta neste computador.";

  // The FC configuration screen only offers Com1 to Com4.
  internal static bool OfferedByFc(string port){int n;return port!=null&&port.StartsWith("COM",StringComparison.OrdinalIgnoreCase)&&int.TryParse(port.Substring(3),NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n>=1&&n<=4;}
  internal static string PortWarning(string port){return OfferedByFc(port)?null:port+" não aparece na tela do Fórmula Certa, que só oferece Com1 a Com4. Se a balança estiver nesta porta, mude o número dela para uma livre entre COM1 e COM4 (Gerenciador de Dispositivos > Porta > Avançado).";}

  // With flow control DEFAULT the FC keeps whatever the port already has. These are the DCB bits that can hurt a 3-wire BK400 link.
  internal static IList<string> InheritedFlags(uint flags){
   var list=new List<string>();
   if((flags&0x4)!=0)list.Add("espera CTS para enviar (fOutxCtsFlow)");
   if((flags&0x8)!=0)list.Add("espera DSR para enviar (fOutxDsrFlow)");
   if((flags&0x40)!=0)list.Add("ignora dados sem DSR (fDsrSensitivity)");
   if((flags&0x100)!=0||(flags&0x200)!=0)list.Add("controle XON/XOFF ligado");
   if(((flags>>4)&3u)==2u)list.Add("DTR em modo handshake");
   if(((flags>>12)&3u)>=2u)list.Add("RTS em modo handshake/toggle");
   if((flags&0x4000)!=0)list.Add("para a leitura a cada erro (fAbortOnError) — com o FC em 7 bits e a BK400 em 8, isso pode travar o peso");
   return list;
  }
  internal static string InheritedText(uint flags){var l=InheritedFlags(flags);return l.Count==0?"Configuração que o FC herda desta porta (fluxo DEFAULT): sem controle de fluxo e sem parada por erro. Bom para a BK400.":"ATENÇÃO — o FC usa controle de fluxo DEFAULT e vai herdar desta porta: "+string.Join("; ",l.ToArray())+". A BK400 não usa nada disso; pode explicar peso que trava ou não chega no FC.";}

  // Default FC register: reads 18 characters (16 + CR LF), needs + or - and takes 11 characters from the 2nd.
  internal const int FcLength=16,FcValueStart=2,FcValueLength=11;
  internal static string FrameProblem(string raw){
   if(raw==null)return "mensagem vazia";
   if(raw.Length!=FcLength)return "tem "+(raw.Length+2)+" caracteres com o Enter, e o FC lê de 18 em 18";
   if(raw[0]!='+'&&raw[0]!='-')return "não começa com + ou -, e o FC exige o sinal (Validação +-)";
   decimal v;string value=raw.Substring(FcValueStart-1,FcValueLength).Trim().Replace(',','.');
   if(!decimal.TryParse(value,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingWhite|NumberStyles.AllowTrailingWhite,CultureInfo.InvariantCulture,out v))return "do 2º ao 12º caractere não há só um número (\""+value+"\"), e o FC dá \"Erro Convertendo\"";
   return null;
  }
  internal static string NegativeNote(string raw){return raw!=null&&raw.Length>0&&raw[0]=='-'?"Peso negativo: com \"Posição Sinal\" vazio no cadastro do FC, ele pode aparecer sem o sinal de menos.":null;}
 }
}
