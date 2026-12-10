using System;using System.Collections.Generic;using System.ComponentModel;using System.Diagnostics;using System.Drawing;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Runtime.InteropServices;using System.Security.Principal;using System.Text;using System.Text.RegularExpressions;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;using Microsoft.Win32;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
public static class RecoveryCycle {
        public static bool CanReadWithoutDeviceReset(int problem, int mappings) {
            return problem == 0 && mappings == 1;
        }
        public static bool AcceptInitialMapping(int mappings, int problem) {
            return mappings == 1 || (mappings == 0 && (problem == 22 || FailedStart(problem)));
        }
        // 10: the driver could not start the port. 43: the driver reported a failure and Windows stopped it.
        public static bool FailedStart(int problem) { return problem == 10 || problem == 43; }
        public static void WaitForState(Func<int> state, int expected, Action<int> wait, Action<string> detail) {
            detail=DiagnosticLog.From(detail).Write;
            string lastState = "indisponível";
            for (int attempt = 0; attempt <= 10; attempt++) {
                int? observed = null;
                try { observed = state(); lastState = observed.Value.ToString(CultureInfo.InvariantCulture); }
                catch (Exception ex) { lastState = "consulta indisponível: " + ex.Message; }
                if (detail != null) detail(SelectedPort.Text("Confirmando COM1: esperado ") + expected + ", observado " + lastState + " (" + attempt + "/10 s).");
                if (observed == expected) return;
                if (observed == 14) throw new RebootPendingException(SelectedPort.Text("O Windows marcou a COM1 com código 14, reinicialização necessária."));
                if (attempt < 10) wait(1);
            }
            throw new Exception(SelectedPort.Text("O Windows não confirmou a mudança da COM1 em 10 segundos. Código esperado: ") + expected + "; último estado: " + lastState + ".");
        }
        public static void EnableDisabled(Action enable, Func<int> state, Action<int> wait, Action confirmed, Action<string> detail = null) {
            enable();
            WaitForState(state, 0, wait, detail);
            DiagnosticLog.From(detail).Notify(confirmed);
        }
        public static void Execute(Action disable,Func<int> state,Action enable,Action<int> wait,Action offConfirmed,Action onConfirmed,Action<string> detail = null) {
            ReliableCycle.Execute(disable,state,enable,wait,offConfirmed,onConfirmed,detail);
        }
    }
}
