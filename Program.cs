using System;
using System.Diagnostics;
using System.Linq;

namespace WildPath {
	internal class Program {
		static void Main(string[] args) {
			Console.WriteLine("Hello, World!");
			Debugger.Break();
			var r = WildPath.Normalize("///dir1/\\dir2\\dir3/file///\\");
			var b = WildPath.Normalize(@"///dir1/\\dir2\\dir3/file///\\");
		}
	}
}
