using System.Reflection;
namespace RepairApp {
 internal static class AppVersion {
  internal static string Info {get{var attributes=typeof(AppVersion).Assembly.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute),false);return attributes.Length==1?((AssemblyInformationalVersionAttribute)attributes[0]).InformationalVersion:typeof(AppVersion).Assembly.GetName().Version.ToString();}}
 }
}
