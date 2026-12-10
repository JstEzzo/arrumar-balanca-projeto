using System;using System.ComponentModel;using System.Text;using RepairApp;
class TestErrorsParser {
 static int n;static void Check(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("OK: "+s);}static bool Fails(Action a){try{a();return false;}catch{return true;}}
 static void Main(){
  var detail=ErrorDetails.From(new SerialSessionException("sessao",new Win32Exception(995)));Check(detail.Code==995&&detail.Origin.StartsWith("Win32"),"995 preservado dentro da falha da sessao");
  detail=ErrorDetails.From(new AggregateException(new InvalidOperationException(),new ConfigurationManagerException(13,"consulta")));Check(detail.Code==13&&detail.Origin.Contains("CONFIGRET"),"CONFIGRET separado de codigo Win32");
  detail=ErrorDetails.From(new OutcomeUnknownException());Check(detail.Origin=="Deadline"&&detail.Code==0,"prazo de aplicativo nao inventa erro do driver");
  var parser=new WeightParser();Check(Fails(delegate{parser.Feed(null,1,null);}),"buffer nulo rejeitado");Check(Fails(delegate{parser.Feed(new byte[1],2,null);}),"contagem fora do buffer rejeitada");Check(Fails(delegate{parser.Feed(new byte[1],-1,null);}),"contagem negativa rejeitada");
  byte[] frame=Encoding.ASCII.GetBytes("S         -0.021g\n\r");for(int i=0;i<200000;i++)parser.Feed(frame,frame.Length,null);Check(parser.Frames==200000&&parser.Last.Value==-0.021m,"transmissao prolongada simulada preserva pesos negativos");Check(parser.LastRaw.Length<512,"ultimo quadro permanece limitado");
  Console.WriteLine("PASS: "+n+" verificacoes de origem dos erros e fluxo simulado prolongado; nenhuma COM acessada.");
 }
}
