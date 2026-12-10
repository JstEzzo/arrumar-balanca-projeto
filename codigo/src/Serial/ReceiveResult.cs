using System;using System.Collections.Generic;using System.ComponentModel;using System.Diagnostics;using System.Drawing;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Runtime.InteropServices;using System.Security.Principal;using System.Text;using System.Text.RegularExpressions;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;using Microsoft.Win32;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
internal sealed class ReceiveResult {
        public WeightParser Parser=new WeightParser(); public bool Restored=true, Cancelled; public string Error=""; public string Before=""; public ReceptionQuality Quality=new ReceptionQuality(); public double Elapsed;
        public bool HasOriginal;public Native.Dcb OriginalDcb;public Native.Timeouts OriginalTimeouts;
        public Exception Failure;
        public int FcMismatch;public string FcProblem="",FcNegative="",FcInherited="";
        internal readonly List<Exception> RestorationFailures=new List<Exception>();
        internal void TryRestore(string stage,Action restore){try{restore();}catch(Exception ex){Restored=false;RestorationFailures.Add(ex);if(Failure==null)Failure=ex;Error+=(Error.Length==0?"":" | ")+stage+": "+ex.Message;}}
        internal void CaptureFailure(Exception error){Failure=error;if(error is OperationCanceledException){Cancelled=true;return;}Error=error.Message;}
    }
}
