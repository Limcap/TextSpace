namespace Limcap.TextSpace.TextFileModuladorCore {
	internal static class Tests {
		static (string wildcard, bool expected)[] testCases = {
			(".", false),                            // Invalid
			("..", false),                           // Invalid
			("*.txt", true),                         // Valid
			("./..", false),                         // Invalid
			("../*.txt", false),                     // Invalid
			("folder/.", false),                     // Invalid
			("folder/..", false),                    // Invalid
			("folder/file.txt", true),               // Valid
			("folder\\file.txt", false),             // Invalid
			(".folder/file.txt", true),              // Valid
			("folder/**", true),                     // Valid
			("folder/**/", true),                    // Valid
			("folder\\**", false),                   // Invalid
			("folder/./*.txt", false),               // Invalid
			("folder/../*.txt", false),              // Invalid
			("folder/folder/*.txt", false),          // Invalid
			("folder/**/*.txt", true),           // Valid
			(".folder/**/*.txt", true),              // Valid
			("fol*/*der/fil*.txt", true),        // Valid
			("fol*/**/*.txt", true),           // Valid
			(".folder/**/folder/*.txt", true),       // Valid
			("folder/**/**/*.txt", false),           // Invalid
			(".folder/**/.folder/*.txt", true),      // Valid
			("folder/**/subfolder/*.txt", false),    // Invalid
			("folder/**/subfolder/**", false),       // Invalid
			("folder/**/file.txt", true),            // Valid
			("folder/**/file.txt/**", false)         // Invalid
		};

		public static void Start() {
			Console.WriteLine("FUNCTION TEST: WildcardAuthority.IsValidWildcard\n");
			var defColor = Console.ForegroundColor;
			foreach (var testCase in testCases) {
				bool result = WildPath.IsValid(testCase.wildcard);
				var pre1 = testCase.expected ? "expected: Valid  " : "expected: Invalid";
				var pre2 = result ? "result: Valid  " : "result: Invalid";
				var pre = $"{pre1}   {pre2}";
				if (result == testCase.expected) {
					Console.ForegroundColor = ConsoleColor.Green;
					Console.Write($"OK!   ");
				}
				else {
					Console.ForegroundColor = ConsoleColor.Red;
					Console.Write($"ER!   ");
				}
				Console.ForegroundColor = defColor;
				Console.WriteLine($"{pre}   {testCase.wildcard}");
			}
		}
	}
}
