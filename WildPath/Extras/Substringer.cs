using System.Diagnostics;
namespace Limcap.TextSpace {
	/// <summary>
	/// A custom, non-allocating enumerator for iterating over string segments.
	/// This is a ref struct to ensure it stays on the stack and avoids heap allocations.
	/// It implements the GetEnumerator pattern to be used in a foreach loop.
	/// </summary>
	public ref struct Substringer {
		public Substringer(ReadOnlySpan<char> str, string separator) : this(str, [separator], false, ShowSeparator.Never) { }
		public Substringer(ReadOnlySpan<char> str, string separator, bool backwards) : this(str, [separator], backwards, ShowSeparator.Never) { }
		public Substringer(ReadOnlySpan<char> str, string separator, int showSeparator) : this(str, [separator], false, (ShowSeparator)showSeparator) { }
		public Substringer(ReadOnlySpan<char> str, string separator, bool backwards, ShowSeparator showSeparator) : this(str, [separator], backwards, showSeparator) { }
		public Substringer(ReadOnlySpan<char> str, string separator, ShowSeparator showSeparator) : this(str, [separator], false, showSeparator) { }
		public Substringer(ReadOnlySpan<char> str, string[] separators) : this(str, separators, false, ShowSeparator.Never ) {}
		public Substringer(ReadOnlySpan<char> str, string[] separators, bool backwards) : this(str, separators, backwards, ShowSeparator.Never ) {}
		public Substringer(ReadOnlySpan<char> str, string[] separators, int showSeparator) : this(str, separators, false, (ShowSeparator)showSeparator ) {}
		public Substringer(ReadOnlySpan<char> str, string[] separators, ShowSeparator showSeparator) : this(str, separators, false, showSeparator ) {}
		public Substringer(ReadOnlySpan<char> str, string[] separators, bool backwards, ShowSeparator showSeparator) {
			_string = str;
			_separators = separators;
			_showSep = showSeparator;
			_curPos = backwards ? _string.Length : 0;
			Current = default;
		}

		private readonly ReadOnlySpan<char> _string;
		private readonly string[] _separators;
		private readonly ShowSeparator _showSep;
		private int _curPos;


		public ReadOnlySpan<char> Current { get; private set; }
		public int CurrentIndex => _curPos;

		public Substringer GetEnumerator() => this;
		//public SpanSegmenter GetEnumerator() => new SpanSegmenter(_string, _separators);

		public bool HasNext() {
			if (_curPos >= _string.Length) return false;
			var (sep, _, _) = FindNextSeparator(_curPos);
			return sep != null; 
		}


		public bool HasPrevious() {
			if (_curPos <= 0) return false;
			var (sep, _, _) = FindPrevSeparator(_curPos);
			return sep != null;
		}


		public bool GoNext() {
			if (_curPos >= _string.Length) return false;
			var (sep, sepIdx, sepLen) = FindNextSeparator(_curPos);
			if (sep == null) {
				Current = _string.Slice(_curPos);
				_curPos = _string.Length;
				return true;
			}
			else if (_showSep == ShowSeparator.AtStart) {
				var (_, nextSepIdx, _) = FindNextSeparator(sepIdx + sepLen);
				var segLen = nextSepIdx == -1 ? _string.Length : (nextSepIdx - _curPos);
				Current = _string.Slice(_curPos, segLen);
				_curPos = nextSepIdx == -1 ? _string.Length : nextSepIdx;
				return true;
			}
			else if (_showSep == ShowSeparator.AtEnd) {
				Current = _string.Slice(_curPos, sepIdx + sepLen);
				_curPos = sepIdx + sepLen;
			}
			else { // ShowSeparator.Never
				Current = _string.Slice(_curPos, sepIdx);
				_curPos = sepIdx + sepLen;
			}
			return true;
		}


		public bool GoPrevious() {
			if (_curPos <= 0) return false;
			var (sep, sepIdx, sepLen) = FindPrevSeparator(_curPos);
			if (sep == null) {
				Current = _string.Slice(0, _curPos);
				_curPos = 0;
				return true;
			}
			else if (_showSep == ShowSeparator.AtStart) {
				var (_, prevSepIdx, _) = FindPrevSeparator(sepIdx);
				var segIdx = prevSepIdx == -1 ? 0 : prevSepIdx + sepLen;
				var segLen = _curPos - segIdx;
				Current = _string.Slice(segIdx, segLen);
				_curPos = segIdx;
				return true;
			}
			else if (_showSep == ShowSeparator.AtEnd) {
				var segIdx = sepIdx;
				var segLen = _curPos - sepIdx;
				Current = _string.Slice(segIdx, segLen);
				_curPos = sepIdx;
				return true;
			}
			else { // ShowSeparator.Never
				var segIdx = sepIdx + sepLen;
				var segLen = _curPos - segIdx;
				Current = _string.Slice(segIdx, segLen);
				_curPos = sepIdx;
				return true;
			}
		}


		private (string sep, int index, int length) FindNextSeparator() => FindNextSeparator(_curPos);
		private (string sep, int index, int length) FindNextSeparator(int startIndex) {
			if (startIndex >= _string.Length) return (null, -1, -1);
			string separator = null;
			int separatorMinIndex = -1;
			int separatorLength = 0;
			foreach (var sep in _separators) {
				int relativeSepIndex = _string.Slice(startIndex).IndexOf(sep.AsSpan());
				if (relativeSepIndex != -1 && (separatorMinIndex == -1 || relativeSepIndex < separatorMinIndex)) {
					separator = sep;
					separatorMinIndex = startIndex + relativeSepIndex;
					separatorLength = sep.Length;
				}
			}
			return (separator, separatorMinIndex, separatorLength);
		}


		public (string sep, int index, int length) FindPrevSeparator() => FindPrevSeparator(_curPos);
		public (string sep, int index, int length) FindPrevSeparator(int startIndex) {
			if (startIndex <= 0) return (null, -1, -1);
			string separator = null;
			int separatorMaxIndex = -1;
			int separatorLength = 0;
			foreach (var sep in _separators) {
				int relativeSepIndex = _string.Slice(0, startIndex).LastIndexOf(sep.AsSpan());
				if (relativeSepIndex != -1 && (separatorMaxIndex == -1 || relativeSepIndex < separatorMaxIndex)) {
					separator = sep;
					separatorMaxIndex = relativeSepIndex;
					separatorLength = sep.Length;
				}
			}
			return (separator, separatorMaxIndex, separatorLength);
		}


		public enum ShowSeparator {
			Never = 0,
			AtStart = -1,
			AtEnd = 1
		}
	}
}
