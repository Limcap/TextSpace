namespace Limcap.TextSpace.WildPathCore {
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
