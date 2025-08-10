using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Limcap.TextSpace.TextFileModuladorCore {
	public static class Aggregator {
		public static void AggregateFilesFromZip(string zipPath, string outputFilePath, string[] wildcards) {
			var (includeWildcards, excludeWildcards) = SplitWildpathsByType(wildcards);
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


		public static void AggregateFilesFromFolder(string folderPath, string outputFilePath, string[] wildcards) {
			var (includeWildcards, excludeWildcards) = SplitWildpathsByType(wildcards);
			using var outputFile = new StreamWriter(outputFilePath, false, Encoding.UTF8);
			// Obtem todos os arquivos e os organiza na ordem desejada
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
		/// Separa um array de wildpaths em dois, um de inclusão e outro de exclusão.
		/// Qualquer wildpath iniciado por `!` é considerado de exclusão.
		/// </summary>
		private static (string[] includeWildpaths, string[] excludeWildpaths) SplitWildpathsByType(string[] wildpaths) {
			// Separa os wildcards de inclusão e exclusão
			var includeWildpaths = wildpaths
				.Where(static w => !w.StartsWith('!')).ToArray();
			var excludeWildpaths = wildpaths
				.Where(static w => w.StartsWith('!'))
				.Select(static w => w[1..]) // Remove o caractere '!' do início
				.ToArray();
			if (includeWildpaths.Length == 0) includeWildpaths = ["*.txt"];
			return (includeWildpaths, excludeWildpaths);
		}


		/// <summary>
		/// Seleciona os arquivos a serem incluídos na agregação.
		/// Para isso, utiliza o camino raiz, os wilpaths todos os arquivos de um determinado caminho raiz, usando os
		/// critérios estabelecidos pelos wildpaths de inclusão e exclusão informados.
		/// </summary>
		/// <exception cref="ArgumentException"></exception>
		private static IEnumerable<string> SelectFiles(string absolutePath, string[] includeWildpaths, string[] excludeWildpaths) {
			var root = DefineRoot(absolutePath);
			var directories = DefineDirectories(root, includeWildpaths, excludeWildpaths);
			var fileRegexes = BuildInclusionRegexForFiles(includeWildpaths);
			//var excludeRegexes = BuildExclusionRegexForFiles(excludeWildpaths);
			foreach (var dir in directories) {
				var dirPath = (root + dir).TrimEnd('.');//.TrimEnd('/');
				var files = Directory.EnumerateFiles(dirPath, "*", SearchOption.TopDirectoryOnly)
					.Select(fp => fp.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
					.Select(fp => fp[dirPath.Length..]);
				foreach (var file in files) {
					foreach(var regex in fileRegexes) {
						if (regex.IsMatch(file)) {
							yield return dirPath + Path.AltDirectorySeparatorChar + file;
							break;
						}
					}
				}
			}
		}


		private static string DefineRoot(string rootPath) {
			//Normaliza o rootPath colocando uma barra no final para indicar diretorio
			rootPath = Path.GetFullPath(rootPath).Replace(Path.DirectorySeparatorChar, '/');
			rootPath = rootPath.EndsWith('/') ? rootPath : $"{rootPath}/";
			if (!Directory.Exists(rootPath)) throw new ArgumentException("The root path is not valid or does not exist.");
			return rootPath;
		}


		/// <summary>
		/// Define os diretórios para busca dos arquivos.
		/// </summary>
		private static List<string> DefineDirectories(string rootPath, string[] inclusionWildpaths, string[] exclusionWildpaths) {
			DefineDirectories_Step1_ListAllPossible(rootPath, out var allDirectories);
			DefineDirectories_Step2_FilterInclude(allDirectories, inclusionWildpaths, out var directoriesToSearch);
			DefineDirectories_Step3_FilterExclude(directoriesToSearch, exclusionWildpaths);
			return directoriesToSearch;
		}


		/// <summary>
		/// Constói os regexes correspondentes aos wildpaths de inclusão.
		/// </summary>
		private static List<Regex> BuildInclusionRegexForFiles(string[] includeWildpaths) {
			var result = new List<Regex>();
			foreach (var iwp in includeWildpaths) {
				var fixedWp = iwp.StartsWith('/') ? iwp : $"//{iwp}";
				var pattern = WildPath.ToRegexPattern(fixedWp, isFullLine:true);
				var regex = new Regex(pattern, RegexOptions.Compiled|RegexOptions.IgnoreCase);
				result.Add(regex);
			}
			return result;
		}


		/// <summary>
		/// Lista todos os diretórios a partir da raiz informada.
		/// </summary>
		private static void DefineDirectories_Step1_ListAllPossible(string rootPath, out List<string> possibilities) {
			var all = Directory.EnumerateDirectories(rootPath, "*", SearchOption.AllDirectories)
			                   .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
			                   .Select(p => GetRelativePath(rootPath, p, addDirectoryDot:true))
			                   .Prepend("/.");
			// Chamamos o GetRelativePath, passando o addDot como true, pois isso vai adicionar o "/."
			// ao final do caminho. Isso é necessário pois um wildpath faz referência a um caminho de
			// arquivo então o match do regex não daria certo sem esse sufixo, pois aqui estamos pegando
			// caminhos de pastas. Apesar de que o `.` não é um path permitido pela validação do wildpath,
			// isso não é um problema, pois como esses caminhos aqui são caminhos reais e não wildpaths,
			// não precisamos fazer a validação, que só ocorre para os wildpaths.
			// Por isso esse técnica funciona bem aqui.
			possibilities = all.ToList();
		}


		/// <summary>
		/// Filtra uma lista de diretorios usando os wildpaths de inclusão como referência.
		/// </summary>
		private static void DefineDirectories_Step2_FilterInclude(IEnumerable<string> allDirectories, string[] inclusionWildpaths, out List<string> directories) {
			directories = new List<string>();
			var directoryInclusionPatterns = DefineDirInclusionFilterRegexPattern(inclusionWildpaths);
			var regexes = directoryInclusionPatterns.Select(pat => new Regex(pat,RegexOptions.Compiled|RegexOptions.IgnoreCase)).ToList();
			foreach (var dir in allDirectories)
				foreach (var regex in regexes)
					if (regex.IsMatch(dir)) {
						directories.Add(dir);
						break;
					}
		}


		/// <summary>
		/// Filtra uma lista de diretórios usando os wildpaths de exclusão como referência.
		/// </summary>
		private static void DefineDirectories_Step3_FilterExclude(List<string> currentSearchDirectories, string[] exclusionWildpaths) {
			var exclusionPatterns = DefineDirExclusionFilterRegexPattern(exclusionWildpaths);
			var regexes = exclusionPatterns.Select(pat => new Regex(pat, RegexOptions.Compiled|RegexOptions.IgnoreCase)).ToList();
			for (int i = currentSearchDirectories.Count - 1; i >= 0; i--) {
				var sd = currentSearchDirectories[i];
				foreach (var regex in regexes) {
					if (regex.IsMatch(sd)) {
						currentSearchDirectories.RemoveAt(i);
						break;
					}
				}
			}
		}


		/// <summary>
		/// Define os regex patterns de inclusão que serão usados para filtrar a lista dos diretórios.
		/// </summary>
		private static List<string> DefineDirInclusionFilterRegexPattern(IEnumerable<string> inclusionWildpaths) {
			var inclusionPatterns = new HashSet<string>();
			foreach (var wp in inclusionWildpaths) {
				// Identifica o segmento do wildpath que se refere ao diretório.
				var folderSegmentEndIndex = wp.LastIndexOf('/') + 1;
				var folderSegment = wp[..folderSegmentEndIndex];
				// Se o folder segment é "" significa que o wildpath se refere a qualquer subdiretório
				// dessa forma adicionamos "//" no incíio, para o regex ser criado corretamente.
				if (folderSegment == "") folderSegment = "//" + folderSegment;
					//inclusionPatterns.Add(@"^(?>(?:[a-zA-Z0-9_.-]+)/)*?$");
				// Agora adicionamos um asterisco ao final do folder segment ifentificado
				// para nos refirirmos a todos os arquivos dentro desse diretório, e criar o regex pattern
				// corretamente.
				folderSegment += "*";
				var pattern = WildPath.ToRegexPattern(folderSegment, isFullLine:true);
				inclusionPatterns.Add(pattern);
			}
			return inclusionPatterns.ToList();
		}


		/// <summary>
		/// Define os regex patterns de exclusão que serão usados para filtrar a lista de diretórios;
		/// </summary>
		private static List<string> DefineDirExclusionFilterRegexPattern(IEnumerable<string> exclusionWildpaths) {
			var exclusionPatterns = new HashSet<string>();
			foreach (var wp in exclusionWildpaths) {
				// Só podemos considerar que um diretório pode ser excluído da busca se o wildpath de exclusão
				// explicitamente termina com //*, pois é a única combinação de wildcards que define que tudo
				// dentro daquele diretório pode ser ignorado.
				// Ex: "/Pasta1//*" define tudo que está dentro da Pasta1.
				if (!wp.EndsWith("//*")) continue;
				var folderSegment = wp;
				// Se o wildpath não começa com uma barra, isso significa, no contexto do TextFileModulator,
				// que esse path é aplicável a qualquer subpath e não somente ao root. Portanto, nesse caso
				// precisamos anexar '//' no inicio.
				if (folderSegment[0] != '/' && folderSegment[1] != '/') folderSegment = "//" + folderSegment;
				var pattern = WildPath.ToRegexPattern(folderSegment, isFullLine:true);
				exclusionPatterns.Add(pattern);
			}
			return exclusionPatterns.ToList();
		}


		/// <summary>
		/// Define um path relativo comparando os paths abslutos targetPath e basePath.
		/// O path resultante é o targetPath após ter o basePath removido.
		/// O resultado é normalizado para padrão linux.
		/// </summary>
		/// <param name="addDirectoryDot">Adiciona uma barra e um ponto ao final do caminho</param>
		public static string GetRelativePath(string rootPath, string targetPath, bool addDirectoryDot = false) {
			int startIndex = targetPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase) ? rootPath.Length-1 : 0;
			int length = targetPath.Length - startIndex;
			// É necessário adicionar uma barra e um ponto ao final do caminho, pois o WildPath só trabalha com
			// paths de arquivo, e o path de arquivo terminado em barra e ponto de refere ao próprio diretório
			if (addDirectoryDot) length += 2;
			Span<char> relativePathSpan = stackalloc char[length];
			for (int i = 0;  i + startIndex < targetPath.Length; i++) {
				char currentChar = targetPath[i + startIndex];
				if (currentChar == '\\') relativePathSpan[i] = '/';
				else relativePathSpan[i] = currentChar;
			}
			var len = relativePathSpan.Length;
			relativePathSpan[len - 2] = '/';
			relativePathSpan[len - 1] = '.';
			if (addDirectoryDot) return new string(relativePathSpan);
			else return new string(relativePathSpan[..(len - 2)]);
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
