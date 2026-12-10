using System;using System.Text;using RepairApp;
class TestWeightImitation {
 static int n;static void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;Console.WriteLine("OK: "+name);}
 static LocalWeightAssessment Assess(string text,int samples){var evidence=new WeightEvidence();var quality=new ReceptionQuality();var parser=new WeightParser();for(int i=1;i<=samples;i++){byte[] bytes=Encoding.ASCII.GetBytes(text);parser.Feed(bytes,bytes.Length,delegate(WeightFrame f){evidence.Record(f);quality.Record(i);});}return evidence.Assess(quality,10,true,false,"");}
 static void Main(){
  var imitation=Assess("S 123.456g\r\n",10);Check(imitation.CompatibleFlow,"simulador que imita quadro valido e reconhecido apenas como fluxo compativel");
  Check(imitation.Description.Contains("Identidade física não comprovada")&&imitation.Description.Contains("FC não verificados"),"imitacao nao recebe identidade fisica nem confirmacao do FC");
  Check(!Assess("123.456\n",10).HasProtocolFrames,"numeros sem unidade nao sao quadros de protocolo");
  Check(!Assess("S 1g\nS 2kg\n",10).CompatibleFlow,"mistura de unidades nao confirma fluxo");
  Check(!Assess("S NaNg\n",10).HasProtocolFrames,"NaN nao imita peso valido");
  Check(!Assess("S 0.021g",1).CompatibleFlow,"texto sem delimitador nao confirma mensagem completa");
  Check(!Assess("S 0.021g\n",1).Continuous,"um quadro isolado nao confirma continuidade");
  var unknown=Assess("X 0.021g\n",10);Check(unknown.CompatibleFlow&&unknown.Description.Contains("estabilidade do protocolo"),"indicador desconhecido nao e inventado como estabilidade metrologica");
  Console.WriteLine("PASS: "+n+" cenarios de imitacao e confianca; somente texto sintetico, sem COM.");
 }
}
