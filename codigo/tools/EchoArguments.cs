using System;using System.Text;
class EchoArguments {static void Main(string[] args){foreach(string arg in args)Console.WriteLine(Convert.ToBase64String(Encoding.Unicode.GetBytes(arg)));}}
