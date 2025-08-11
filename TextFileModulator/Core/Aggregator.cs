using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Limcap.TextSpace.TextFileModuladorCore {
	public static class Aggregator {
		public static void AggregateFilesFromZip(string zipPath, string outputFilePath, string[] wildpaths) {
			var (includeWildcards, excludeWildcards) = TextFileModulator.NormalizeWildpaths(wildpaths);
			using var zip = ZipFile.OpenRead(zipPath);
			using var outputFileWriter = new StreamWriter(outputFilePath, false, Encoding.UTF8);
			var entries = zip.Entries
				.Where(entry => includeWildcards.Any(w => MatchesWildcard(entry.FullName, w)) && !excludeWildcards.Any(w => MatchesWildcard(entry.FullName, w)))
				.OrderBy(entry => entry.FullName.Count(c => c == '/')) // Prioriza arquivos na raiz
				.ThenBy(entry => entry.FullName, StringComparer.OrdinalIgnoreCase); // Ordena alfabeticamente
			foreach (var entry in entries) {
				WriteFileWithSeparator(outputFileWriter, entry.FullName.Replace("\\", "/"), async () => {
					using var entryStream = entry.Open();
					using var reader = new StreamReader(entryStream, Encoding.UTF8);
					string content = await reader.ReadToEndAsync();
					await outputFileWriter.WriteLineAsync(content);
				});
			}
		}


		public static void AggregateFilesFromFolder(string folderPath, string outputFilePath, string[] wildpaths) {
			var (includeWildcards, excludeWildcards) = TextFileModulator.NormalizeWildpaths(wildpaths);
			using var outputFile = new StreamWriter(outputFilePath, false, Encoding.UTF8);
			var filePaths = WildPath.SelectFiles(folderPath, includeWildcards, excludeWildcards);
			Debugger.Break();
			foreach (var filePath in filePaths) {
				var relativeFilePath = WildPath.CarveRelativePath(folderPath, filePath);
				WriteFileWithSeparator(outputFile, relativeFilePath, async () => {
					using (var reader = new StreamReader(filePath, Encoding.UTF8)) {
						string content = await reader.ReadToEndAsync();
						await outputFile.WriteLineAsync(content);
					}
				});
			}
		}


		private static string DefineRoot(string absolutePath) {
			//Normaliza o rootPath colocando uma barra no final para indicar diretorio
			absolutePath = Path.GetFullPath(absolutePath).Replace(Path.DirectorySeparatorChar, '/').TrimEnd('/');
			if (!Directory.Exists(absolutePath)) throw new ArgumentException("The root path is not valid or does not exist.");
			return absolutePath;
		}


		/// <summary>
		/// Define um path relativo comparando os paths abslutos targetPath e basePath.
		/// O path resultante é o targetPath após ter o basePath removido.
		/// O resultado é normalizado para padrão linux.
		/// </summary>
		/// <param name="addDirectoryDot">Adiciona uma barra e um ponto ao final do caminho</param>
		public static string GetRelativePath(string rootPath, string targetPath, bool addDirectoryDot = false) {
			int startIndex = targetPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase) ? rootPath.Length : 0;
			int length = targetPath.Length - startIndex;
			// É necessário adicionar uma barra e um ponto ao final do caminho, pois o WildPath só trabalha com
			// paths de arquivo, e o path de arquivo terminado em barra e ponto de refere ao próprio diretório
			length += 2;
			Span<char> relativePathSpan = stackalloc char[length];
			relativePathSpan[length - 2] = '/';
			relativePathSpan[length - 1] = '.';
			for (int i = 0;  i + startIndex < targetPath.Length; i++) {
				char currentChar = targetPath[i + startIndex];
				if (currentChar == '\\') relativePathSpan[i] = '/';
				else relativePathSpan[i] = currentChar;
			}
			if (addDirectoryDot)	return new string(relativePathSpan);
			else return new string(relativePathSpan[..(length - 2)]);
		}


		public static string GenerateDefaultOutputPath(string inputPath) {
			string currentDirectory = Directory.GetCurrentDirectory();
			string baseName = Path.GetFileNameWithoutExtension(inputPath);
			if (Directory.Exists(inputPath)) {
				baseName = new DirectoryInfo(inputPath).Name;
			}
			string outputPath = Path.Combine(currentDirectory, $"{baseName}.agg.txt");

			// Evita sobrescrever arquivos existentes
			int counter = 1;
			while (File.Exists(outputPath)) {
				outputPath = Path.Combine(currentDirectory, $"{baseName}({counter}).agg.txt");
				counter++;
			}
			return outputPath;
		}


		private static void WriteFileWithSeparator(StreamWriter outputFile, ReadOnlySpan<char> relativePath, Func<Task> writeContent) {
			outputFile.WriteLine("# ============================================================");
			outputFile.WriteLine($"# {relativePath}");
			outputFile.WriteLine("# ------------------------------------------------------------");
			outputFile.WriteLine();
			writeContent();
			outputFile.WriteLine();
		}


		private static bool MatchesWildcard(string path, string wildcard) {
			var pattern = WildPath.ToRegexPattern(wildcard);
			var isMatch = Regex.IsMatch(path, pattern, RegexOptions.IgnoreCase);
			return isMatch;
		}
	}
}
