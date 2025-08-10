using System.Text;

namespace Limcap.TextSpace {
	public static class WildPathExtras {

		/// <summary>
		/// Normalizes a path by converting backslashes to forward slashes,
		/// collapsing multiple slashes into one, and removing any leading/trailing slashes.
		/// This implementation uses a StringBuilder and a character loop to avoid
		/// intermediate string allocations, improving performance.
		/// </summary>
		/// <param name="path">The input path string.</param>
		/// <returns>A normalized path string.</returns>
		internal static string CollapseSlashes1(string path) {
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
		/// Normalizes a path by converting backslashes to forward slashes,
		/// collapsing multiple slashes into one, and removing any leading slash.
		/// </summary>
		/// <param name="path">A file or folder path</param>
		/// <returns>The path, normalized.</returns>
		public static string CollapseSlashes2(string path) {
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
		internal static int FindNextNonSlashIndex(string str, int startIndex = 0) {
			var nextNonSlashIndex = startIndex;
			for (int i = startIndex; i < str.Length; i++)
				if (str[i] == '/' || str[i] == '\\') nextNonSlashIndex++;
				else break;
			return nextNonSlashIndex < str.Length ? nextNonSlashIndex : str.Length;
		}
	}
}
