using System.Text.RegularExpressions;

namespace Limcap.TextSpace {
	/// <summary>
	/// A static class for handling 'wildcard' paths, which can contain
	/// special characters like '?' (single character), '*' (part of a name),
	/// and '**' (any number of names).
	/// </summary>
	public static class WildPath {


		/// <summary>
		/// Regex for checking for any invalid sequence of chars in the entire path.
		/// <br/>Breakdown:
		/// <br/>|: The OR operator.
		/// <br/>(//.*//): Matches multiple pairs of forward slashes.
		/// <br/>\*{2,}: Matches two or more consecutive asterisks.
		/// <br/>/\.+/: Matches one or more dots inside forward slashes.
		/// <br/>[^a-zA-Z0-9_.*-?\/]: Matches any character that is not an allowed character. This includes backslashes and any other non-whitelisted characters.
		/// </summary>
		//private static readonly Regex _invalidCharactersRegex = new Regex(@"(//.*//)|\*{2,}|/\.+/|[^a-zA-Z0-9_.*-?\/]", RegexOptions.Compiled);
		private static readonly Regex _invalidCharactersRegex = new Regex(@"\*{2,}|/(?:\.|\.\.)/|[^a-zA-Z0-9_.*-?\/]", RegexOptions.Compiled);


		/// <summary>
		/// Checks if the path is valid. A path is valid if it:
		/// <br/>- Contains only alphanumerical characters, underscore, dots, question marks, asterisks and foward slashes.
		/// <br/>- Has no more than one pair of foward slashes
		/// <br/>- Do not have any sequence of dots only inside fowards slashes
		/// <br/>- Do not have consecutive asterisks
		/// </summary>
		/// <param name="path">The string to validate.</param>
		/// <returns>True if the path is valid, otherwise false.</returns>
		public static bool IsValid(string path) {
			// 1. Path must not be null or empty.
			if (string.IsNullOrEmpty(path)) return false;
			// 2. All characters must be valid.
			if (_invalidCharactersRegex.IsMatch(path)) return false;
			// Path is valid!
			else return true;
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
			// Note1: Because Regex.Escape has already been applied, // has become \/\/
			// Note2: The `(?>` at the start of the replacement is a subtle performance optimization called an atomic group.
			//        It tells the regex engine not to backtrack inside this group, which is appropriate for this pattern.
			//regex = regex.Replace(@"//", @"/(?>(?:[.*-?]*[a-zA-Z0-9_][a-zA-Z0-9_.*-?]*?)/)+");
			//regex = Regex.Replace(regex, @"^//", @"(?>(?:[a-zA-Z0-9_.-]+)/)*");
			regex = regex.Replace(@"//", @"/(?>(?:[a-zA-Z0-9_.-]+)/)*");
			return isFullLine ? $"^{regex}$" : regex;
		}
	}
}
