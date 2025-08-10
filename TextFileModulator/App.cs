using System.Diagnostics;

namespace Limcap.TextSpace.TextFileModuladorCore {
	internal class App {
		public static void Main(string[] args) {
			Debugger.Break();
			//args = ["merge", "*.cs,*.csproj,*.sln,!.vs//*,!.git//*,!bin/Debug//*,!obj//*", "D:/Projetos/Limcap/TextSpace"];
			args = ["merge", "//*.cs,*.csproj,/*.sln,!.vs//*,Notas.txt,!.git//*,!//Debug//*,!obj//*", "D:/Projetos/Limcap/TextSpace/TextFileModulator", "./TextFileModulator.agg.txt"];
			if (args.Length < 1) {
				DisplayHelp();
			}
			else {
				string operation = args[0].ToLower();
				switch (operation) {
					case "merge":
					HandleAggregation(args.Skip(1).ToArray());
					break;
					case "split":
					HandleSegregation(args.Skip(1).ToArray());
					break;
					default:
					Console.WriteLine("Error: First parameter must be 'merge', 'split' or 'help'.");
					DisplayHelp();
					break;
				}
			}
		}




		private static void HandleAggregation(string[] args) {
			var (wildcards, inputPath, outputFilePath) = ParseMergeArguments(args);
			if (string.IsNullOrEmpty(inputPath)) {
				Console.WriteLine("Error! Input path is required for merge operation. Provide a valid folder or ZIP file path.");
				return;
			}
			if (File.Exists(inputPath) && inputPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) {
				TextFileModulator.AggregateFromZip(inputPath, outputFilePath, wildcards);
			}
			else if (Directory.Exists(inputPath)) {
				TextFileModulator.AggregateFromFolder(inputPath, outputFilePath, wildcards);
			}
			else {
				Console.WriteLine("Error: Input path is neither a valid ZIP file nor an existing folder. Check if the path exists and is accessible.");
				return;
			}
			Console.WriteLine($"Files successfully merged into: {outputFilePath}");
		}



		private static (string[] wildcards, string inputPath, string outputPath) ParseMergeArguments(string[] args) {
			string[] wildcards = { "*.txt" };
			string inputPath = null;
			string outputPath = null;
			int index = 0;
			// Verifica se o primeiro argumento é um wildcard
			if (args.Length > 0 && !args[0].EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && !Directory.Exists(args[0])) {
				wildcards = args[0]
						.Split(',', StringSplitOptions.RemoveEmptyEntries)
						.Select(w => ValidateWildcard(w))
						.ToArray();
				index++;
			}
			// Caminho de entrada
			if (args.Length > index) inputPath = args[index++];
			// Caminho de saída
			if (args.Length > index) outputPath = args[index];
			else if (!string.IsNullOrEmpty(inputPath)) outputPath = Aggregator.GenerateDefaultOutputPath(inputPath);

			return (wildcards, inputPath, outputPath);
		}



		private static string ValidateWildcard(string wildcard) {
			// Remove o caractere '!' para validação, se existir
			string basicWildcard = wildcard.StartsWith("!") ? wildcard.Substring(1) : wildcard;
			if (string.IsNullOrWhiteSpace(basicWildcard))
				throw new ArgumentException($"Invalid wildcard: '{wildcard}'. Wildcards must not be an empty pattern.");
			if (!WildPath.IsValid(basicWildcard))
				throw new ArgumentException($"Invalid wildcard: '{wildcard}'. Wildcards must not contain invalid characters.");
			return wildcard;
		}



		private static void HandleSegregation(string[] args) {
			if (args.Length < 1) {
				Console.WriteLine("Error: Input file path is required for split operation.");
				return;
			}
			string inputPath = args[0];
			string outputPath = args.Length > 1 ? args[1] : null;
			if (!File.Exists(inputPath)) {
				Console.WriteLine("Error: Input file does not exist.");
				return;
			}
			TextFileModulator.Segregate(inputPath, outputPath);
			Console.WriteLine($"File successfully split into: {outputPath ?? "current directory"}");
		}


		public static void DisplayHelp() {
			Console.WriteLine();
			Console.WriteLine(" Text File Modulator");
			Console.WriteLine(" =============================================================================");
			Console.WriteLine(" A tool for merging and splitting text files");
			Console.WriteLine(" -----------------------------------------------------------------------------");
			Console.WriteLine();
			Console.WriteLine(" Usage:");
			Console.WriteLine();
			Console.WriteLine(" merge [wildcards] <input-path> [output-path]");
			Console.WriteLine(" - Merges text files from a folder or ZIP file into a single output file.");
			Console.WriteLine(" - Wildcards: Optional; Specify file patterns to include or exclude.");
			Console.WriteLine("   Declare multiple wildcards separating them with a comma.");
			Console.WriteLine("   `!` at the start specifies an exclude pattern.");
			Console.WriteLine("   `*` matches any sequence of characters.");
			Console.WriteLine("   `**` matches any sequence of characters across multiple folder levels.");
			Console.WriteLine("   If no wildcards are provided, only '*.txt' files will be included.");
			Console.WriteLine("   Examples: ");
			Console.WriteLine("     \"*.md,!tmp/**/*.md\":  include all .md except the ones inside 'tmp' folder");
			Console.WriteLine("                           and subfolders.");
			Console.WriteLine("     \"*.txt,*.md,!tmp/**\": includes all .txt and .md files but excludes any file");
			Console.WriteLine("                           inside 'tmp' folder and subfolders");
			Console.WriteLine(" - Input-path: Mandatory; Can be a folder or a ZIP file.");
			Console.WriteLine(" - Output-path: Optional; Must end with '.txt'. If not provided, a default");
			Console.WriteLine("   output file will be generated.");
			Console.WriteLine();
			Console.WriteLine(" split <input-file> [output-path]");
			Console.WriteLine(" - Splits a merged text file back into its original structure.");
			Console.WriteLine(" - Input-file: Mandatory; The merged text file to split.");
			Console.WriteLine(" - Output-path: Optional; Can be a folder or a ZIP file (ending with '.zip').");
			Console.WriteLine("   If output path is a folder, it must be empty or non-existent.");
			Console.WriteLine();
			Console.WriteLine(" help | -h | --help");
			Console.WriteLine(" - Displays this help message.");
		}
	}
}
