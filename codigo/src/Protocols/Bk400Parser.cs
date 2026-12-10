using System;using System.Collections.Generic;using System.ComponentModel;using System.Diagnostics;using System.Drawing;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Runtime.InteropServices;using System.Security.Principal;using System.Text;using System.Text.RegularExpressions;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;using Microsoft.Win32;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
public sealed class WeightParser {
        readonly StringBuilder pending = new StringBuilder();
        static readonly Regex pattern = new Regex(@"^\s*(?<status>[A-Za-z?])?\s*(?<number>[+-]?\s*\d+(?:[.,]\d+)?)\s*(?<unit>kg|mg|g)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        public int Bytes, Frames, Unrecognized, Oversize; public string LastRaw = ""; public WeightFrame Last;
        bool dropping;
        public void Feed(byte[] data, int count, Action<WeightFrame> onFrame) {
            if(data==null)throw new ArgumentNullException("data");if(count<0||count>data.Length)throw new ArgumentOutOfRangeException("count");if(Bytes>int.MaxValue-count)throw new InvalidOperationException("Limite de bytes do parser atingido.");
            Bytes += count;
            for (int i=0;i<count;i++) {
                char c=(char)data[i];
                if (c=='\r'||c=='\n') {
                    if (dropping) { dropping=false; pending.Clear(); continue; }
                    if (pending.Length>0) { string line=pending.ToString(); pending.Clear(); Parse(line,onFrame); }
                } else if (!dropping) {
                    if (pending.Length>=512) { Oversize++; dropping=true; pending.Clear(); }
                    else pending.Append(c);
                }
            }
        }
        void Parse(string raw, Action<WeightFrame> callback) {
            LastRaw = raw;
            Match m=pattern.Match(raw);
            decimal number;
            if (!m.Success || !decimal.TryParse(Regex.Replace(m.Groups["number"].Value,@"\s+", "").Replace(',','.'), NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out number)) { Unrecognized++; return; }
            Last=new WeightFrame { Value=number,Unit=m.Groups["unit"].Value.ToLowerInvariant(),Indicator=m.Groups["status"].Value,Raw=raw };
            Frames++; if(callback!=null)callback(Last);
        }
    }
}
