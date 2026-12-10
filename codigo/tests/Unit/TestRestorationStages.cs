using System;using System.ComponentModel;using RepairApp;
class TestRestorationStages {
 static int pass,fail;static void Check(bool ok,string name){if(ok){pass++;Console.WriteLine("OK: "+name);}else{fail++;Console.WriteLine("FAIL: "+name);}}
 static int Main(){
  for(int broken=0;broken<3;broken++){var calls=new int[4];var original=new Win32Exception(995);Exception observed=null;int captured=broken;Action<int> run=delegate(int i){calls[i]++;if(i==captured)throw original;};try{RestorationSteps.Run(delegate{run(0);},delegate{run(1);},delegate{run(2);},delegate{run(3);});}catch(Exception ex){observed=ex;}
   Check(calls[0]==1&&calls[1]==1&&calls[2]==1&&calls[3]==1&&observed!=null&&(object.ReferenceEquals(observed,original)||object.ReferenceEquals(observed.InnerException,original)),"falha na etapa"+broken+" nao impede as outras etapas e preserva causa995");
  }
  var first=new Win32Exception(995);var second=new Win32Exception(1);RestorationStepsFailure all=null;try{RestorationSteps.Run(delegate{throw first;},delegate{throw second;},delegate{},delegate{});}catch(RestorationStepsFailure ex){all=ex;}catch(Exception){}Check(all!=null&&all.Failures.Count==2&&object.ReferenceEquals(all.InnerException,first)&&ErrorDetails.From(all).Code==995,"duas falhas ficam registradas sem substituir o codigo original");
  var unknown=new OutcomeUnknownException();bool preserved=false;int following=0;try{RestorationSteps.Run(delegate{throw unknown;},delegate{following++;},delegate{following++;},delegate{following++;});}catch(OutcomeUnknownException ex){preserved=object.ReferenceEquals(ex,unknown);}Check(preserved&&following==0,"operacao nativa ainda pendente impede etapas concorrentes");
  int healthy=0;RestorationSteps.Run(delegate{healthy++;},delegate{healthy++;},delegate{healthy++;},delegate{healthy++;});Check(healthy==4,"restauracao saudavel executa cada etapa uma vez");
  Console.WriteLine((fail==0?"PASS: ":"RESULT: ")+pass+" verificacoes aprovadas; "+fail+" falhas; restauracao simulada sem COM.");return fail==0?0:1;
 }
}
