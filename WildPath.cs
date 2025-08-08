using System;
using System.IO;
using System.Linq;
using System.Text;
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

		// Regex for checking for any invalid characters in the entire path.
		private static readonly Regex _invalidCharactersRegex = new Regex(@"[^a-zA-Z0-9_.*-?\/]", RegexOptions.Compiled);


		/// <summary>
		/// Normalizes a path by converting backslashes to forward slashes,
		/// collapsing multiple slashes into one, and removing any leading slash.
		/// </summary>
		/// <param name="path">A file or folder path</param>
		/// <returns>The path, normalized.</returns>
		public static string Normalize(string path) {
			if (string.IsNullOrEmpty(path)) return string.Empty;
			var sb = new StringBuilder(path.Length);
			char c = path[0];
			int i = 0;
			// Skips leading slashes
			if (c == '/' || c == '\\') i = FindNextNonSlashIndex(path, i);
			// Collapses internal slashes and skips trailing slashes
			while (i < path.Length) {
				c = path[i];
				if (c == '/' || c == '\\') {
					i = FindNextNonSlashIndex(path, i);
					if (i < path.Length) sb.Append("/");
				}
				else {
					sb.Append(c);
					i++;
				}
			}
			return sb.ToString();
		}


		/// <summary>
		/// Finds and return the next index in a string that is not a slash,
		/// starting from the index specified
		/// </summary>
		public static int FindNextNonSlashIndex(string str, int startIndex = 0) {
			var nextNonSlashIndex = startIndex;
			for (int i = startIndex; i < str.Length; i++)
				if (str[i] == '/' || str[i] == '\\') nextNonSlashIndex++;
				else break;
			return nextNonSlashIndex < str.Length ? nextNonSlashIndex : str.Length;
		}


		/// <summary>
		/// Normalizes a path by converting backslashes to forward slashes,
		/// collapsing multiple slashes into one, and removing any leading/trailing slashes.
		/// This implementation uses a StringBuilder and a character loop to avoid
		/// intermediate string allocations, improving performance.
		/// </summary>
		/// <param name="path">The input path string.</param>
		/// <returns>A normalized path string.</returns>
		private static string Normalize2(string path) {
			if (string.IsNullOrEmpty(path)) return string.Empty;
			var sb = new StringBuilder(path.Length);
			int i = 0;
			// Skip all leading slashes and backslashes
			while (i < path.Length && (path[i] == '/' || path[i] == '\\')) i++;
			// Loop through the rest of the path, collapsing internal slashes and handling non-separators
			while (i < path.Length) {
				char c = path[i];
				// Append a single separator and skip any consecutive slashes or backslashes
				if (c == '/' || c == '\\') {
					sb.Append('/');
					while (i < path.Length && (path[i] == '/' || path[i] == '\\')) i++;
				}
				else {
					sb.Append(c);
					i++;
				}
			}
			// Final check to remove a trailing slash, if one was appended.
			if (sb.Length > 0 && sb[sb.Length - 1] == '/') sb.Length--;
			return sb.ToString();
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
		/// The core validation logic for a normalized path, now using a non-allocating character loop
		/// to avoid redundant checks and `Substring` calls, with the help of a dedicated SpanSegmenter struct.
		/// This method is private and assumes the path is already normalized.
		/// </summary>
		/// <param name="path">The normalized path string to validate.</param>
		/// <returns>True if the path is valid, otherwise false.</returns>
		private static bool _IsValid(string path) {
			// 1. Path must not be null or empty.
			if (string.IsNullOrEmpty(path)) return false;
			// 2. All characters must be valid.
			if (_invalidCharactersRegex.IsMatch(path)) return false;
			// Use the new SpanSegmenter ref struct to iterate through the path without allocations.
			int doubleAsteriskCount = 0;
			foreach (var segment in new SpanSegmenter(path, '/')) {
				// 3. Names cannot be empty or just dots.
				if (segment.IsEmpty || segment.SequenceEqual(".".AsSpan())) return false;
				// 4. Double asterisks can only appear once and must be a full segment.
				if (segment.SequenceEqual("**".AsSpan())) {
					doubleAsteriskCount++;
					if (doubleAsteriskCount > 1) return false;
				}
				// `**` cannot be mixed with other characters. This checks for segments like `a**b`.
				else if (segment.IndexOf("**".AsSpan()) != -1) return false;
			}
			// 5. Check if the double asterisk count rule was met.
			return doubleAsteriskCount <= 1;
		}


		/// <summary>
		/// Converts a valid wildcard path into a regular expression.
		/// Throws an ArgumentException if the path is invalid.
		/// </summary>
		/// <param name="path">The valid wildcard path.</param>
		/// <returns>A regular expression string that matches the path.</param>
		/// <exception cref="ArgumentException">Thrown if the path is not valid.</exception>
		public static string ConvertToRegex(string path) {
			if (!IsValid(path))
				throw new ArgumentException("The provided path is not a valid WildPath.", nameof(path));
			// Step 1: Normalize the path and then split it into segments.
			string normalizedPath = Normalize(path);
			string[] segments = normalizedPath.Split('/');
			// Step 2: Convert each segment to its regex equivalent.
			var regexSegments = segments.Select(segment => {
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


	/// <summary>
	/// A custom, non-allocating enumerator for iterating over path segments.
	/// This is a ref struct to ensure it stays on the stack and avoids heap allocations.
	/// It implements the GetEnumerator pattern to be used in a foreach loop.
	/// </summary>
	public ref struct SpanSegmenter {
		public SpanSegmenter(string str, char separator) : this(str.AsSpan(), separator) {}
		private SpanSegmenter(ReadOnlySpan<char> str, char separator) {
			_string = str;
			_separator = separator;
			_currentPosition = 0;
			Current = default;
		}

		private readonly ReadOnlySpan<char> _string;
		private readonly char _separator;
		private int _currentPosition;
		
		public ReadOnlySpan<char> Current { get; private set; }

		/// <summary>
		/// Allows this object to be used in a 'foreach' loop.
		/// </summary>
		public SpanSegmenter GetEnumerator() => new SpanSegmenter(_string, _separator);
		public bool MoveNext() {
			if (_currentPosition >= _string.Length) return false;
			int nextSeparatorIndex = _string.Slice(_currentPosition).IndexOf(_separator);
			if (nextSeparatorIndex == -1) {
				Current = _string.Slice(_currentPosition);
				_currentPosition = _string.Length;
				return true;
			}
			else {
				Current = _string.Slice(_currentPosition, nextSeparatorIndex);
				_currentPosition += nextSeparatorIndex + 1;
				return true;
			}
		}
	}
}
