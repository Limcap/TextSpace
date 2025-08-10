using System;
using System.Diagnostics;
using System.Linq;

namespace Limcap.TextSpace.WildPathCore {
	internal class Program {
		static void Main(string[] args) {
			Console.WriteLine("Hello, World!");
			Debugger.Break();
			var rawPath1 = "///dir1/\\dir2\\dir3/file///\\";
			var rawPath2 = "/c/users/leo.lino/project*/x?/bin//*.cs";
			var fixedPath1a = WildPathExtras.CollapseSlashes1(rawPath1);
			var fixedPath1b = WildPathExtras.CollapseSlashes2(rawPath1);
			var regex = WildPath.ToRegexPattern(rawPath2);
		}
	}
}
