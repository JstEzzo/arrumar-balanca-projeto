using System;using System.Collections.Generic;using System.ComponentModel;using System.Diagnostics;using System.Drawing;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Runtime.InteropServices;using System.Security.Principal;using System.Text;using System.Text.RegularExpressions;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;using Microsoft.Win32;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
public static class PnpResult {
        public static void Validate(int exitCode, string output) {
            string text = (output ?? "").ToLowerInvariant();
            if(exitCode==1641)throw new RebootPendingException("O Windows retornou 1641: reinicialização iniciada. O aplicativo não solicitou reboot; preserve o contexto desta operação.");
            if (exitCode == 3010 || exitCode == 1641 ||
                Regex.IsMatch(text, @"aguardando.*reinici|pending.*(?:reboot|restart)|reboot.*required")) {
                throw new RebootPendingException(SelectedPort.Text("O Windows está aguardando reinicialização para concluir uma operação anterior da COM1. Salve o trabalho e reinicie este computador."));
            }
            if(exitCode==50)throw new NotSupportedException("O Windows retornou erro 50: operação não suportada neste estado/sistema. O ciclo não foi confirmado. "+(output??"").Trim());
            if (exitCode != 0 || text.Contains("falha ao ") || text.Contains("failed to ")) {
                throw new Exception(SelectedPort.Text("O Windows recusou a operação na COM1. Código de saída: ") + exitCode + ". " + (output ?? "").Trim());
            }
        }
    }
}
