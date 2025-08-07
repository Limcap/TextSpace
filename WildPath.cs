using System.Text.RegularExpressions;

namespace WildPath {
	/// <summary>
	/// A static class for handling 'wildcard' paths, which can contain
	/// special characters like '?' (single character), '*' (part of a name),
	/// and '**' (any number of names).
	/// </summary>
	public static class WildPath {
		// Regex for normalizing slashes: replaces backslashes and sequences of forward slashes.
		private static readonly Regex _normalizeRegex = new Regex(@"\\|/{2,}", RegexOptions.Compiled);

		// Regex for validating characters within a name segment.
		private static readonly Regex _nameCharactersRegex = new Regex(@"^[a-zA-Z0-9_.*-?]+$", RegexOptions.Compiled);

		/// <summary>
		/// Normalizes a path by converting backslashes to forward slashes,
		/// collapsing multiple slashes into one, and removing any leading slash.
		/// </summary>
		/// <param name="path">The input path string.</param>
		/// <returns>A normalized path string.</returns>
		public static string Normalize(string path) {
			if (string.IsNullOrEmpty(path))
				return string.Empty;
			// Replace backslashes with forward slashes and collapse multiple slashes.
			string normalized = _normalizeRegex.Replace(path, "/");
			// Remove a leading slash if it exists.
			if (normalized.StartsWith("/"))
				normalized = normalized.Substring(1);
			// Remove a trailing slash if it exists, to avoid empty segments.
			if (normalized.EndsWith("/") && normalized.Length > 1)
				normalized = normalized.Substring(0, normalized.Length - 1);
			return normalized;
		}

		/// <summary>
		/// Checks if a path is valid based on the defined rules.
		/// This method first normalizes the path and then performs validation.
		/// </summary>
		/// <param name="path">The path string to validate.</param>
		/// <returns>True if the path is valid, otherwise false.</returns>
		public static bool IsValid(string path) {
			if (string.IsNullOrEmpty(path)) return false;
			string normalizedPath = Normalize(path);
			return _IsValid(normalizedPath);
		}

		/// <summary>
		/// The core validation logic for a normalized path.
		/// This method is private and assumes the path is already normalized.
		/// </summary>
		/// <param name="path">The normalized path string to validate.</param>
		/// <returns>True if the path is valid, otherwise false.</returns>
		private static bool _IsValid(string path) {
			// 1 - Path cannot be null, empty, or just composed of slashes after normalization.
			if (string.IsNullOrEmpty(path)) return false;
			// 2 - Split the path into segments (names).
			string[] segments = path.Split('/');
			// 3 - Check for rules related to segments.
			bool hasDoubleAsterisk = false;
			foreach (var segment in segments) {
				// 3.1 - Names cannot be empty or composed only of dots (e.g., ".." is invalid).
				if (string.IsNullOrEmpty(segment) || segment.All(c => c == '.')) return false;
				// 3.2 - Double asterisks can only appear once in the path.
				if (segment == "**") {
					if (hasDoubleAsterisk) return false;
					hasDoubleAsterisk = true;
					continue;
				}
				// 3.3 - Check for adjacent asterisks.
				if (segment.Contains("**")) return false;
				// 3.4 - Check for valid characters within the name segment.
				// The name must only contain alphanumeric, underscore, dots, question marks, and asterisks.
				if (!_nameCharactersRegex.IsMatch(segment)) return false;
			}
			return true;
		}

		/// <summary>
		/// Converts a valid wildcard path into a regular expression.
		/// Throws an ArgumentException if the path is invalid.
		/// </summary>
		/// <param name="path">The valid wildcard path.</param>
		/// <returns>A regular expression string that matches the path.</returns>
		/// <exception cref="ArgumentException">Thrown if the path is not valid.</exception>
		public static string ConvertToRegex(string path) {
			if (!IsValid(path))
				throw new ArgumentException("The provided path is not a valid WildPath.", nameof(path));
			// Step 1: Normalize the path and then split it into segments.
			string normalizedPath = Normalize(path);
			string[] segments = normalizedPath.Split('/');
			// Step 2: Convert each segment to its regex equivalent.
			var regexSegments = segments.Select(segment =>
			{
				// Double asterisk matches any character, including slashes.
				if (segment == "**") return ".*";
				else {
					// Escape literal regex characters in the segment, then handle wildcards.
					string escaped = Regex.Escape(segment);
					// Replace '?' with '.' (any character except slash)
					escaped = escaped.Replace(@"\?", "[^/]");
					// Replace '*' with '[^/]*' (any number of characters except slash).
					escaped = escaped.Replace(@"\*", "[^/]*");
					return escaped;
				}
			});
			// Step 3: Join the segments with a slash separator and anchor the regex.
			string regexPattern = string.Join(@"\/", regexSegments);
			return $"^{regexPattern}$";
		}
	}
}
