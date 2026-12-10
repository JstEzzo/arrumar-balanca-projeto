using System;using System.Runtime.InteropServices;
namespace RepairApp {
 internal static class ClipboardMessages {
  internal static string Failure(Exception error){if(error==null)throw new ArgumentNullException("error");var external=error as ExternalException;string cause;
   if(external!=null&&external.ErrorCode==unchecked((int)0x800401D0))cause="A área de transferência está ocupada. Tente novamente.";
   else if(error is UnauthorizedAccessException||external!=null&&external.ErrorCode==unchecked((int)0x80070005))cause="Sem permissão para acessar a área de transferência. Consulte o suporte.";
   else cause="Ocorreu uma falha inesperada ao acessar a área de transferência.";
   return "Não foi possível copiar o diagnóstico. "+cause+" O diagnóstico continua disponível e pode ser exportado.";
  }
 }
}
