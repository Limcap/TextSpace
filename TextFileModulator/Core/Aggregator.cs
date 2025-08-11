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
			var files = SelectFiles(folderPath, includeWildcards, excludeWildcards);
			foreach (var file in files) {
				WriteFileWithSeparator(outputFile, Path.GetRelativePath(folderPath, file).Replace("\\", "/"), async () => {
					using (var reader = new StreamReader(file, Encoding.UTF8)) {
						string content = await reader.ReadToEndAsync();
						await outputFile.WriteLineAsync(content);
					}
				});
			}
		}


		/// <summary>
		/// Seleciona os arquivos a serem incluídos na agregação.
		/// Para isso, utiliza o camino raiz, os wilpaths todos os arquivos de um determinado caminho raiz, usando os
		/// critérios estabelecidos pelos wildpaths de inclusão e exclusão informados.
		/// </summary>
		/// <exception cref="ArgumentException"></exception>
		private static IEnumerable<string> SelectFiles(string absolutePath, string[] inclusionWildpaths, string[] exceptionWildpaths) {
			var root = DefineRoot(absolutePath);
			var directories = DefineDirectories(root, inclusionWildpaths, exceptionWildpaths);
			var selectorMap = WildPath.ComputeSelectorMap(inclusionWildpaths, exceptionWildpaths);
			foreach (var dir in directories) {
				var dirPath = Path.Combine(root + dir);
				var files = Directory.EnumerateFiles(dirPath, "*", SearchOption.AllDirectories)
					.Select(fp => fp.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
					.Select(fp => fp[(dirPath.Length-1)..]);
				foreach (var file in files) {
					foreach(var selector in selectorMap) {
						var inclusionRegex = selector.Key.Regex;
						if (inclusionRegex.IsMatch(file)) {
							var shouldInclude = true;
							foreach (var exception in selector.Value) {
								var exceptionRegex = exception.Regex;
								if (!exceptionRegex.IsMatch(file)) continue;
								else { shouldInclude = false; break; }
							}
							if (!shouldInclude) break;
							yield return dirPath + Path.AltDirectorySeparatorChar + file;
							break;
						}
					}
				}
			}
		}


		private static string DefineRoot(string absolutePath) {
			//Normaliza o rootPath colocando uma barra no final para indicar diretorio
			absolutePath = Path.GetFullPath(absolutePath).Replace(Path.DirectorySeparatorChar, '/').TrimEnd('/');
			if (!Directory.Exists(absolutePath)) throw new ArgumentException("The root path is not valid or does not exist.");
			return absolutePath;
		}


		/// <summary>
		/// Define os diretórios para busca dos arquivos.
		/// </summary>
		private static IEnumerable<string> DefineDirectories(string root, string[] inclusionWildpaths, string[] exclusionWildpaths) {
			var all = Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
									 .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
									 .Select(p => GetRelativePath(root, p, addDirectoryDot:false))
									 .Prepend("/");
			// Chamamos o GetRelativePath, passando o addDot como true, pois isso vai adicionar o "/."
			// ao final do caminho. Isso é necessário pois um wildpath faz referência a um caminho de
			// arquivo então o match do regex não daria certo sem esse sufixo, pois aqui estamos pegando
			// caminhos de pastas. Apesar de que o `.` não é um path permitido pela validação do wildpath,
			// isso não é um problema, pois como esses caminhos aqui são caminhos reais e não wildpaths,
			// não precisamos fazer a validação, que só ocorre para os wildpaths.
			// Por isso esse técnica funciona bem aqui.
			return all.ToList();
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


		private static void WriteFileWithSeparator(StreamWriter outputFile, string relativePath, Func<Task> writeContent) {
			outputFile.WriteLine("# ============================================================");
			outputFile.WriteLine($"# /{relativePath}");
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
