using System.Diagnostics;using System.Text;
namespace RepairApp {
 internal static class NativeToolText {
  // Redirected PnPUtil output observed on the target uses the system ANSI
  // page (1252), not OEM 850 or the parent console's UTF-8. This product
  // targets .NET Framework, where Encoding.Default is the system ANSI page.
  // Do not derive it from the user's selected culture or change global state.
  internal static void Configure(ProcessStartInfo info){info.StandardOutputEncoding=Encoding.Default;info.StandardErrorEncoding=Encoding.Default;}
 }
}
