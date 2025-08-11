using System.Diagnostics;
using System.Text.RegularExpressions;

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
		public static string ToRegexPattern(string path, bool isFullLine = false, bool performValidation = true) {
			if (performValidation && !IsValid(path))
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
		/// Selects files to be included in the aggregation from a given root path,
		/// using the specified inclusion and exclusion wildpaths.
		/// The directories are traversed in a sorted order to ensure consistent results.
		/// </summary>
		/// <param name="absolutePath">The root directory to start the search from.</param>
		/// <param name="inclusionWildpaths">An array of wildpaths for inclusion.</param>
		/// <param name="exceptionWildpaths">An array of wildpaths for exclusion.</param>
		/// <exception cref="ArgumentException">Thrown if the root path is invalid or does not exist.</exception>
		public static IEnumerable<string> SelectFiles(string absolutePath, string[] inclusionWildpaths, string[] exceptionWildpaths) {
			var rootPath = AdjustRootPath(absolutePath);
			var selectorMap = ComputeSelectorMap(inclusionWildpaths, exceptionWildpaths);
			var allFilePaths = SelectAllFiles(rootPath);
			foreach (var filePath in allFilePaths) {
				foreach (var selector in selectorMap) {
					var relativePath = CarveRelativePath(rootPath, filePath);
					if (!isMatch(relativePath, selector)) continue;
					yield return filePath;
					break;
				}
			}
			static bool isMatch(ReadOnlySpan<char> path, KeyValuePair<WildTuple, List<WildTuple>> criteria) {
				var includeRule = criteria.Key;
				var excludeRules = criteria.Value;
				if (!includeRule.Regex.IsMatch(path)) return false;
				return !isException(path, excludeRules);
			}
			static bool isException(ReadOnlySpan<char> path, List<WildTuple> exceptionRules) {
				foreach (var rule in exceptionRules) if (rule.Regex.IsMatch(path)) return true;
				return false;
			}
		}

		/// <summary>
		/// A helper method that recursively traverses a directory, yielding all file paths in a sorted order.
		/// </summary>
		private static IEnumerable<string> SelectAllFiles(string rootPath) {
			var directoriesToVisit = new Queue<string>();
			directoriesToVisit.Enqueue(rootPath);
			while (directoriesToVisit.Count > 0) {
				var currentDir = directoriesToVisit.Dequeue();
				// Enumerate and sort files in the current directory.
				var filePaths = Directory.EnumerateFiles(currentDir, "*", SearchOption.TopDirectoryOnly);
				foreach (var filePath in filePaths) yield return FixSlashes(rootPath, filePath);
				// Enumerate, sort, and enqueue subdirectories for later traversal.
				var subdirectories = Directory.EnumerateDirectories(currentDir, "*", SearchOption.TopDirectoryOnly);
				foreach (var subdirectory in subdirectories) directoriesToVisit.Enqueue(subdirectory);
			}
		}


		private static unsafe string FixSlashes(string rootPath, string filePath) {
			var startIndex = rootPath.Length;
			fixed (char* ptr = filePath) {
				var span = new Span<char>(ptr, filePath.Length);
				for (int i = 0; i + startIndex < span.Length; i++) {
					char currentChar = span[i + startIndex];
					if (currentChar == '\\') span[i + startIndex] = '/';
				}
			}
			return filePath;
		}


		public static ReadOnlySpan<char> CarveRelativePath(string rootPath, string filePath) {
			int startIndex = rootPath.Length;
			int length = filePath.Length - startIndex;
			var span = filePath.AsSpan()[rootPath.Length..];
			return span;
		}


		private static string AdjustRootPath(string absolutePath) {
			var root = Path.GetFullPath(absolutePath).Replace(Path.DirectorySeparatorChar, '/').TrimEnd('/');
			if (!Directory.Exists(root)) throw new ArgumentException("The root path is not valid or does not exist.");
			return root;
		}


		/// <summary>
		/// Computes a map of inclusion wildpaths to the exception wildpaths that apply to them.
		/// The result includes the compiled Regex object for all wilpaths.
		/// The result can be used to select files, easily applying the map to filepaths.
		/// </summary>
		/// <param name="inclusionWPaths">A list of all inclusion wildpaths.</param>
		/// <param name="exceptionWPaths">A list of all exception wildpaths.</param>
		/// <returns>A dictionary where each inclusion wildpath is a key, and its value is a list of applicable exception wildpaths.</returns>
		public static Dictionary<WildTuple, List<WildTuple>> ComputeSelectorMap(IEnumerable<string> inclusionWPaths, IEnumerable<string> exceptionWPaths) {
			var map = new Dictionary<WildTuple, List<WildTuple>>();
			var inclusionWTuple = inclusionWPaths.Select(wp => new WildTuple(wp)).ToList();
			var exclusionWTuple = exceptionWPaths.Select(wp => new WildTuple(wp)).ToList();
			foreach (var iwt in inclusionWTuple) {
				var applicablePatterns = SelectApplicableExceptions(iwt.Wildpath, exceptionWPaths);
				//if (!applicablePatterns.Any()) continue;
				var ewr = applicablePatterns.Select(pat => exclusionWTuple.First(ewt => ewt.Wildpath == pat)).ToList();
				map.Add(iwt, ewr);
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
		/// This implementation performs a backward segment-by-segment comparison for improved efficiency
		/// and cleaner logic, especially when dealing with the "//" wildcard.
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
			// Use SpanSegmenter for backward iteration to avoid allocations.
			var separators = new[] { "//", "/" };
			var masterSegmenter = new SpanSegmenter(master, separators, true);
			var suitorSegmenter = new SpanSegmenter(suitor, separators, true);
			while (suitorSegmenter.MoveNext()) {
				// If we run out of master segments but not suitor segments, it's not a subset, unless the last master segment was a greedy wildcard.
				if (!masterSegmenter.MoveNext()) return masterSegmenter.Current.IsEmpty;
				var suitorSegment = suitorSegmenter.Current;
				var masterSegment = masterSegmenter.Current;
				// Check for greedy wildcard in master path.
				if (masterSegment.IsEmpty) {
					// The greedy wildcard matches any number of preceding suitor segments.
					// We need to advance the master segmenter to the next segment to check against the suitor.
					// If we've processed all master segments (meaning the last one was a greedy wildcard), it's a match.
					if (!masterSegmenter.MoveNext()) return true;
					var nextMasterSegment = masterSegmenter.Current;
					string masterRegexPattern = ToRegexPattern(nextMasterSegment.ToString(), isFullLine: true);
					bool matchFound = false;
					// Consume suitor segments until we find a match for the next master segment.
					while (suitorSegmenter.MoveNext()) {
						suitorSegment = suitorSegmenter.Current;
						if (Regex.IsMatch(suitorSegment.ToString(), masterRegexPattern)) {matchFound = true; break;}
					}
					if (!matchFound) return false;
				}
				// Check if the segments match.
				else {
					if (masterSegment.Contains('*') || masterSegment.Contains('?')) {
						var masterRegexPattern = ToRegexPattern(masterSegment.ToString(), false, false);
						var yes1 = Regex.IsMatch(suitorSegment, masterRegexPattern);
						if (!yes1) {
							var suitorRegexPattern = ToRegexPattern(suitorSegment.ToString(), false, false);
							var yes2 = Regex.IsMatch(masterSegment, suitorRegexPattern);
							if (!yes2) return false;
						}
					}
					else if (!suitorSegment.Equals(masterSegment, StringComparison.Ordinal)) return false;
				}
			}
			// If we've processed all suitor segments, we must also have processed all master segments
			// or the remaining master segments must be a greedy wildcard.
			if (!masterSegmenter.MoveNext()) return true;
			return masterSegmenter.Current.IsEmpty;
		}


		/// <summary>
		/// A helper structure to associte a wilpath to its corresponding regex
		/// </summary>
		[DebuggerDisplay("{Wildpath}")]
		public struct WildTuple {
			public WildTuple(string wildpath) {
				if (!IsValid(wildpath)) throw new ArgumentException("Wildpath is not valid");
				var pattern = ToRegexPattern(wildpath, isFullLine:true);
				this.Regex = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);
				this.Wildpath = wildpath;
			}
			public readonly Regex Regex;
			public readonly string Wildpath;
		}
	}
}
