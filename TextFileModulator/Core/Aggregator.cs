using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Limcap.TextSpace.TextFileModuladorCore {
	public static class Aggregator {
		public static void AggregateFilesFromZip(string zipPath, string outputFilePath, string[] wildcards) {
			var (includeWildcards, excludeWildcards) = SepareteWildcardTypes(wildcards);
			using (var zip = ZipFile.OpenRead(zipPath)) {
				using (var outputFileWriter = new StreamWriter(outputFilePath, false, Encoding.UTF8)) {
					var entries = zip.Entries
						.Where(entry => includeWildcards.Any(w => MatchesWildcard(entry.FullName, w)) && !excludeWildcards.Any(w => MatchesWildcard(entry.FullName, w)))
						.OrderBy(entry => entry.FullName.Count(c => c == '/')) // Prioriza arquivos na raiz
						.ThenBy(entry => entry.FullName, StringComparer.OrdinalIgnoreCase); // Ordena alfabeticamente
					foreach (var entry in entries) {
						WriteFileWithSeparator(outputFileWriter, entry.FullName.Replace("\\", "/"), async () => {
							using (var entryStream = entry.Open())
							using (var reader = new StreamReader(entryStream, Encoding.UTF8)) {
								string content = await reader.ReadToEndAsync();
								await outputFileWriter.WriteLineAsync(content);
							}
						});
					}
				}
			}
		}



		public static void AggregateFilesFromFolder(string folderPath, string outputFilePath, string[] wildcards) {
			var (includeWildcards, excludeWildcards) = SepareteWildcardTypes(wildcards);
			using (var outputFile = new StreamWriter(outputFilePath, false, Encoding.UTF8)) {
				// Obtem todos os arquivos e os organiza na ordem desejada
				var orderedFiles = GetOrderedFilesInFolder(folderPath, includeWildcards, excludeWildcards);

				foreach (var file in orderedFiles) {
					WriteFileWithSeparator(outputFile, Path.GetRelativePath(folderPath, file).Replace("\\", "/"), async () => {
						using (var reader = new StreamReader(file, Encoding.UTF8)) {
							string content = await reader.ReadToEndAsync();
							await outputFile.WriteLineAsync(content);
						}
					});
				}
			}
		}



		private static (string[] includeWildcards, string[] excludeWildcards) SepareteWildcardTypes(string[] wildcards) {
			// Separa os wildcards de inclusão e exclusão
			var includeWildcards = wildcards
				.Where(w => !w.StartsWith("!")).ToArray();
			var excludeWildcards = wildcards
				.Where(w => w.StartsWith("!"))
				.Select(w => w.Substring(1)) // Remove o caractere '!' do início
				.ToArray();
			if (!includeWildcards.Any()) includeWildcards = ["*.txt"];
			return (includeWildcards, excludeWildcards);
		}



		private static IEnumerable<string> GetOrderedFilesInFolder(string folderPath, string[] includeWildcards, string[] excludeWildcards) {
			// Lista para armazenar os arquivos ordenados
			var orderedFiles = new List<string>();

			// Adiciona os arquivos na raiz primeiro
			var allRootFiles = Directory.GetFiles(folderPath, "*", SearchOption.TopDirectoryOnly);
			var rootFiles = allRootFiles
				.Where(path => {
					var f = path.Substring(folderPath.Length);
					return includeWildcards.Any(w => MatchesWildcard(f, w)) && !excludeWildcards.Any(w => MatchesWildcard(f, w));
				})
				.OrderBy(file => file, StringComparer.OrdinalIgnoreCase);
			orderedFiles.AddRange(rootFiles);
			// Adiciona os arquivos das subpastas recursivamente
			var subfolders = Directory.GetDirectories(folderPath, "*", SearchOption.TopDirectoryOnly)
				.Where(path => {
					var p = path.Substring(folderPath.Length) + "/**";
					var ok = excludeWildcards.Any(w => MatchesWildcard(p, w));
					return !ok;
				})
				.OrderBy(dir => dir, StringComparer.OrdinalIgnoreCase).ToList();
			foreach (var subfolder in subfolders) {
				var selectedFiles = GetOrderedFilesInFolder(subfolder, includeWildcards, excludeWildcards);
				orderedFiles.AddRange(selectedFiles);
			}
			return orderedFiles;
		}



		public static string GenerateDefaultOutputPath(string inputPath) {
			string currentDirectory = Directory.GetCurrentDirectory();
			string baseName = Path.GetFileNameWithoutExtension(inputPath);
			if (Directory.Exists(inputPath)) {
				baseName = new DirectoryInfo(inputPath).Name;
			}
			string outputPath = Path.Combine(currentDirectory, $"{baseName}.merged.txt");

			// Evita sobrescrever arquivos existentes
			int counter = 1;
			while (File.Exists(outputPath)) {
				outputPath = Path.Combine(currentDirectory, $"{baseName}({counter}).merged.txt");
				counter++;
			}
			return outputPath;
		}



		private static void WriteFileWithSeparator(StreamWriter outputFile, string relativePath, Func<Task> writeContent) {
			outputFile.WriteLine("# ============================================================");
			outputFile.WriteLine($"# /{relativePath}");
			outputFile.WriteLine("# ------------------------------------------------------------");
			outputFile.WriteLine();
			writeContent();
			outputFile.WriteLine();
		}



		private static bool MatchesWildcard(string path, string wildcard) {
			var pattern = WildPath.ConvertToRegex(wildcard);
			var isMatch = Regex.IsMatch(path, pattern, RegexOptions.IgnoreCase);
			return isMatch;
		}
	}
}
