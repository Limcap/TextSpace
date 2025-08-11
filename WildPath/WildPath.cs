using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Limcap.TextSpace {
	/// <summary>
	/// A static class for handling 'wildpath'.
	/// </summary>
	/// <remarks>
	/// WildPaths are patterns that identify real file paths.
	/// The rules are:
	/// - A wildpath is composed of one or more segments.
	/// - A segment has the following structure:
	/// -- Always start with '/' or '//';
	/// -- Cannot be only '/' or '//';
	/// -- After the inital slash(es) only alphanumeric chars, underscores, dots, question marks and asterisks are allowed;
	/// -- Asterisks cannot be consecutive. Asterisk is a wildcard that can be replaced by any number of valid real path characters;
	/// -- A question mark is a wildcard that can be replaced by a single valid real path character;
	/// -- '//' means any number of path segments;
	/// - Valid real path characters are: alphanumerical characters, underscores, dashes and dots;
	/// - A wildpath cannot end with a slash
	/// </remarks>
	public static class WildPath {

		/// Regex rule to check for invalid patterns.
		/// - Path does not start with a slash.
		/// - Three or more consecutive slashes anywhere in the path.
		/// - The special segments '.' or '..'.
		/// - Consecutive asterisks (**).
		/// - Any characters outside of the allowed set: alphanumerical, underscore, dot, asterisk, dash, question mark and foward slash.
		/// - Path ends with a slash.
		private static readonly Regex _invalidWildpathRule = new Regex(@"^[^/]|/{3,}|/\.{1,2}(?:/|$)|\*{2,}|[^a-zA-Z0-9_.*-?\/]|/$", RegexOptions.Compiled);


		/// <summary>
		/// Checks if the path is valid. A path is valid if it:
		/// </summary>
		public static bool IsValid(string wildpath) {
			// 1. Path must not be null or empty.
			if (string.IsNullOrEmpty(wildpath)) return false;
			// 2. No invalid sequence should exist.
			if (_invalidWildpathRule.IsMatch(wildpath)) return false;
			// Path is valid!
			else return true;
		}


		public static string Normalize(string wildpath) {
			if (wildpath.Length > 0 && wildpath[0] != '/') return $"//{wildpath}";
			return wildpath;
		}


		/// <summary>
		/// Converts a valid wildpath string into a regular expression.
		/// </summary>
		/// <param name="path">The valid wildcard path.</param>
		/// <returns>A regular expression string that matches the path.</param>
		/// <exception cref="ArgumentException">Thrown if the path is not valid.</exception>
		public static string ToRegexPattern(string path, bool isFullLine = false) {
			if (!IsValid(path))
				throw new ArgumentException("The provided path is not a valid WildPath.", nameof(path));
			// Escape literal regex characters.
			var regex = Regex.Escape(path);
			// Replace '?' to match any character except slash.
			// Note: Because of Regex.Escape, we must replace the escaped versions (\?).
			regex = regex.Replace(@"\?", "[a-zA-Z0-9_.-]");
			// Replace '*' to match any number of characters except slash.
			// Note: Because of Regex.Escape, we must replace the escaped versions (\*).
			regex = regex.Replace(@"\*", "[a-zA-Z0-9_.-]*");
			// Replace '//' to match any number of path segments.
			// Note: The `(?>` at the start of the replacement is a subtle performance optimization called an atomic group.
			//       It tells the regex engine not to backtrack inside this group, which is appropriate for this pattern.
			regex = regex.Replace(@"//", @"/(?>(?:[a-zA-Z0-9_.-]+)/)*");
			return isFullLine ? $"^{regex}$" : regex;
		}


		/// <summary>
		/// Seleciona os arquivos a serem incluídos na agregação.
		/// Para isso, utiliza o camino raiz, os wilpaths todos os arquivos de um determinado caminho raiz, usando os
		/// critérios estabelecidos pelos wildpaths de inclusão e exclusão informados.
		/// </summary>
		/// <exception cref="ArgumentException"></exception>
		public static IEnumerable<string> SelectFiles(string absolutePath, string[] inclusionWildpaths, string[] exceptionWildpaths) {
			var root = NormalizeRootPath(absolutePath);
			var directories = DefineDirectories(root, inclusionWildpaths, exceptionWildpaths);
			var selectorMap = ComputeSelectorMap(inclusionWildpaths, exceptionWildpaths);
			foreach (var dir in directories) {
				var dirPath = Path.Combine(root + dir);
				var files = Directory.EnumerateFiles(dirPath, "*", SearchOption.AllDirectories)
					.Select(fp => fp.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
					.Select(fp => fp[(dirPath.Length-1)..]);
				foreach (var file in files) {
					foreach (var selector in selectorMap) {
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


		private static string NormalizeRootPath(string absolutePath) {
			var root = Path.GetFullPath(absolutePath).Replace(Path.DirectorySeparatorChar, '/').TrimEnd('/');
			if (!Directory.Exists(root)) throw new ArgumentException("The root path is not valid or does not exist.");
			return root;
		}


		/// <summary>
		/// Define os diretórios para busca dos arquivos.
		/// </summary>
		private static IEnumerable<string> DefineDirectories(string root, string[] inclusionWildpaths, string[] exclusionWildpaths) {
			var all = Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
									 .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
									 .Select(p => GetSubpath(root, p, addDirectoryDot:false))
									 .Prepend("/");
			return all.ToList();
		}


		/// <summary>
		/// Define um path relativo comparando os paths abslutos targetPath e basePath.
		/// O path resultante é o targetPath após ter o basePath removido.
		/// O resultado é normalizado para padrão linux.
		/// </summary>
		/// <param name="addDirectoryDot">Adiciona uma barra e um ponto ao final do caminho</param>
		private static string GetSubpath(string rootPath, string targetPath, bool addDirectoryDot = false) {
			int startIndex = targetPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase) ? rootPath.Length : 0;
			int length = targetPath.Length - startIndex;
			// É necessário adicionar uma barra e um ponto ao final do caminho, pois o WildPath só trabalha com
			// paths de arquivo, e o path de arquivo terminado em barra e ponto de refere ao próprio diretório
			length += 2;
			Span<char> relativePathSpan = stackalloc char[length];
			relativePathSpan[length - 2] = '/';
			relativePathSpan[length - 1] = '.';
			for (int i = 0; i + startIndex < targetPath.Length; i++) {
				char currentChar = targetPath[i + startIndex];
				if (currentChar == '\\') relativePathSpan[i] = '/';
				else relativePathSpan[i] = currentChar;
			}
			if (addDirectoryDot) return new string(relativePathSpan);
			else return new string(relativePathSpan[..(length - 2)]);
		}


		/// <summary>
		/// Computes a map of inclusion wildpaths to the exception wildpaths that apply to them.
		/// The result includes the compiled Regex object for all wilpaths.
		/// The result can be used to select files, easily applying the map to filepaths.
		/// </summary>
		/// <param name="inclusionWildpaths">A list of all inclusion wildpaths.</param>
		/// <param name="exceptionWildpaths">A list of all exception wildpaths.</param>
		/// <returns>A dictionary where each inclusion wildpath is a key, and its value is a list of applicable exception wildpaths.</returns>
		public static Dictionary<WildRegex, List<WildRegex>> ComputeSelectorMap(IEnumerable<string> inclusionWildpaths, IEnumerable<string> exceptionWildpaths) {
			var map = new Dictionary<WildRegex, List<WildRegex>>();
			var inWildRegex = inclusionWildpaths.Select(w => new WildRegex(w)).ToList();
			var exWildRegex = exceptionWildpaths.Select(w => new WildRegex(w)).ToList();
			foreach (var iwr in inWildRegex) {
				var applicablePatterns = SelectApplicableExceptions(iwr.Wildpath, exceptionWildpaths);
				//if (!applicablePatterns.Any()) continue;
				var ewr = applicablePatterns.Select(a => exWildRegex.First( wr => wr.Wildpath == a)).ToList();
				map.Add(iwr, ewr);
			}
			return map;
		}


		/// <summary>
		/// Computes a map of inclusion wildpaths to the exception wildpaths that apply to them.
		/// </summary>
		/// <param name="inclusionWildpaths">A list of all inclusion wildpaths.</param>
		/// <param name="exceptionWildpaths">A list of all exception wildpaths.</param>
		/// <returns>A dictionary where each inclusion wildpath is a key, and its value is a list of applicable exception wildpaths.</returns>
		public static Dictionary<string, List<string>> ComputeWildpathMap(IEnumerable<string> inclusionWildpaths, IEnumerable<string> exceptionWildpaths) {
			var exceptionMap = new Dictionary<string, List<string>>();
			foreach (var inclusionPath in inclusionWildpaths) {
				var applicableExceptions = SelectApplicableExceptions(inclusionPath, exceptionWildpaths);
				exceptionMap.Add(inclusionPath, applicableExceptions);
			}
			return exceptionMap;
		}


		/// <summary>
		/// Picks out the exception wildpaths that are applicable to the given wildpath.
		/// </summary>
		/// <param name="wildpath">The wildpath to compare against.</param>
		/// <param name="exceptionWildpaths">A list of all candidate exception wildpaths.</param>
		/// <returns>The list of exception wildpaths that are a subset of the given wildpath.</returns>
		private static List<string> SelectApplicableExceptions(string wildpath, IEnumerable<string> exceptionWildpaths) {
			var applicableExceptions = new List<string>();
			foreach (var exceptionPath in exceptionWildpaths)
				if (IsSubsetOf(wildpath, exceptionPath))
					applicableExceptions.Add(exceptionPath);
			return applicableExceptions;
		}


		/// <summary>
		/// Checks if a 'suitor' wildpath is a more specific subset of a 'master' wildpath.
		/// </summary>
		/// <remarks>
		/// It works by comparing the paths segment-by-segment using SpanSegmenter to avoid allocations.
		/// </remarks>
		/// <param name="master">The master (or inclusion) wildpath to compare against.</param>
		/// <param name="suitor">The suitor (or exception) wildpath to check.</param>
		/// <returns>True if the suitor is a valid subset of the master, otherwise false.</returns>
		public static bool IsSubsetOf(string master, string suitor) {
			// An invalid path cannot be a subset or superset.
			if (!IsValid(suitor) || !IsValid(master)) return false;
			// Check segments one by one
			var masterSegments = new SpanSegmenter(master, ["//","/"], -1);
			var suitorSegments = new SpanSegmenter(suitor, ["//","/"], -1);
			while (suitorSegments.MoveNext()) {
				if (!masterSegments.MoveNext()) return false;
				var suitorSegment = suitorSegments.Current;
				var masterSegment = masterSegments.Current;
				// Segment is "//"
				if (masterSegment.IsEmpty) {
					// If wildpath segments ends, candidate segments must also end.
					if (!masterSegments.MoveNext()) return !suitorSegments.MoveNext();
					var nextMasterSegment = masterSegments.Current;
					bool matchFound = false;
					while (suitorSegments.MoveNext()) {
						if (suitorSegments.Current.Equals(nextMasterSegment, StringComparison.Ordinal)) {
							matchFound = true;
							break;
						}
					}
					if (!matchFound) return false;
				}
				// Segment is exact match, continue to the next segments.
				else if (suitorSegment.Equals(masterSegment, StringComparison.Ordinal)) continue;
				// Segment contains wildcards
				else if (masterSegment.Contains('*') || masterSegment.Contains('?')) {
					// We need to check if the suitor segment is a valid match for this wildcard pattern.
					string masterRegexPattern = ToRegexPattern(masterSegment.ToString());
					if (!Regex.IsMatch(suitorSegment.ToString(), masterRegexPattern)) return false;
					return true;
				}
				// Segments don't match and the master segment has no wildcards.
				else return false;
			}
			// If all suitor segments are consumed, all master segments must also be consumed.
			return !masterSegments.MoveNext();
		}


		/// <summary>
		/// A helper structure to associte a wilpath to its corresponding regex
		/// </summary>
		[DebuggerDisplay("{Wildpath}")]
		public struct WildRegex {
			public WildRegex(string wildpath) {
				if (!IsValid(wildpath)) throw new ArgumentException("Wildpath is noot valid");
				var pattern = ToRegexPattern(wildpath, isFullLine:true);
				this.Regex = new Regex(pattern, RegexOptions.IgnoreCase|RegexOptions.Compiled);
				this.Wildpath = wildpath;
			}
			public readonly Regex Regex;
			public readonly string Wildpath;
		}
	}
}
