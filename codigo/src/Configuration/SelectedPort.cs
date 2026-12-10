using System;using System.Text.RegularExpressions;
namespace RepairApp {
 public static class SelectedPort {
  static string name="COM1";public static string Name {get{return name;}}
  public static bool Valid(string p){return p!=null&&Regex.IsMatch(p,@"^COM[1-9][0-9]{0,3}$",RegexOptions.IgnoreCase);}
  public static void Set(string p){if(!Valid(p))throw new ArgumentException("Nome de porta COM inválido.");name=p.ToUpperInvariant();}
  public static string Text(string value){return value.Replace("COM1",Name);}
 }
 internal sealed class PortPick {public readonly string Port,Description;public PortPick(string p,string d){Port=p;Description=d;}public override string ToString(){return Port+" — "+Description;}}
}
