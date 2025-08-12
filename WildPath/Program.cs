using System;
using System.Diagnostics;
using System.Linq;

namespace Limcap.TextSpace.WildPathCore {
	internal class Program {
		static void Main(string[] args) {
			args = new string[] { "D:/Projetos", "*.csproj,!bin//*,!obj//*" };
			Debugger.Break();
			if (args.Length < 1) {
				Console.WriteLine("Incorrect use. You must pass as argument a path");
				return;
			}
			var roothPath = Path.GetFullPath(args[0]);
			if (args.Length < 2) {
				Console.WriteLine("Incorrect use. You must pass as arguments a list of wildpaths separated by comma");
				return;
			}
			var wildpaths = args[1];
			var inclusionWildpaths = wildpaths.Split(',').Where(w => !w.StartsWith("!")).Select(w => WildPath.Normalize(w)).ToArray();
			var exceptionWildpaths = wildpaths.Split(',').Where(w => w.StartsWith("!")).Select(w => WildPath.Normalize(w[1..])).ToArray();
			var files = WildPath.SelectFiles(roothPath, inclusionWildpaths, exceptionWildpaths);
			foreach(var file in files) {
				Console.WriteLine($"{file}");
			}
			Debugger.Break();

			//var rawPath1 = "///dir1/\\dir2\\dir3/file///\\";
			//var rawPath2 = "/c/users/leo.lino/project*/x?/bin//*.cs";
			//var fixedPath1a = WildPathExtras.CollapseSlashes1(rawPath1);
			//var fixedPath1b = WildPathExtras.CollapseSlashes2(rawPath1);
			//var regex = WildPath.ToRegexPattern(rawPath2);
		}
	}
}
