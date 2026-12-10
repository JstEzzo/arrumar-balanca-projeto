using System;using RepairApp;
class TestSerialControlModes {
 static int Main(){int pass=0,fail=0;for(uint dtr=0;dtr<4;dtr++)for(uint rts=0;rts<4;rts++){
  uint flags=1u|(dtr<<4)|(rts<<12);bool mustBlock=dtr>=2||rts>=2;bool actual=SerialReceiver.AutomaticControlActive(flags);bool preserved=(SerialReceiver.ReceiveFlags(flags)&0x3030u)==(flags&0x3030u);
  if(actual==mustBlock&&preserved){pass++;Console.WriteLine("OK: DTR="+dtr+" RTS="+rts+" bloqueado="+actual+"; bits preservados");}else{fail++;Console.WriteLine("FAIL: DTR="+dtr+" RTS="+rts+" esperado="+mustBlock+" observado="+actual);}
 }Console.WriteLine((fail==0?"PASS: ":"RESULT: ")+pass+" combinacoes aprovadas; "+fail+" falhas; nenhuma linha serial alterada.");return fail==0?0:1;}
}
