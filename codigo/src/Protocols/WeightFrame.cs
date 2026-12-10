using System;using System.Collections.Generic;using System.ComponentModel;using System.Diagnostics;using System.Drawing;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Runtime.InteropServices;using System.Security.Principal;using System.Text;using System.Text.RegularExpressions;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;using Microsoft.Win32;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
public sealed class WeightFrame {
        public decimal Value; public string Unit, Raw, Indicator;
        public string Display { get { return Value.ToString("0.000#########################", CultureInfo.GetCultureInfo("pt-BR")) + " " + Unit; } }
    }
}
