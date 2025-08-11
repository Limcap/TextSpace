using System.Diagnostics;

namespace Limcap.TextSpace {
	/// <summary>
	/// A custom, non-allocating enumerator for iterating over path segments.
	/// This is a ref struct to ensure it stays on the stack and avoids heap allocations.
	/// It implements the GetEnumerator pattern to be used in a foreach loop.
	/// </summary>
	public ref struct SpanSegmenter {
		public SpanSegmenter(ReadOnlySpan<char> str, string[] separators, int separatorOption, bool fromEnd = false) : this(str, separators, fromEnd = false, (ShowSeparator)separatorOption) { }
		public SpanSegmenter(ReadOnlySpan<char> str, string[] separators, bool fromEnd = false) : this(str, separators, fromEnd, ShowSeparator.Never ) {}
		public SpanSegmenter(ReadOnlySpan<char> str, string[] separators, bool fromEnd = false, ShowSeparator separatorOption = ShowSeparator.Never) {
			_string = str;
			_separators = separators;
			_showSep = separatorOption;
			_curPos = fromEnd ? _string.Length : 0;
			_fromEnd = fromEnd;
			Current = default;
		}

		private readonly ReadOnlySpan<char> _string;
		private readonly string[] _separators;
		private readonly ShowSeparator _showSep;
		private int _curPos;
		private readonly bool _fromEnd;


		public ReadOnlySpan<char> Current { get; private set; }

		public SpanSegmenter GetEnumerator() => this;
		//public SpanSegmenter GetEnumerator() => new SpanSegmenter(_string, _separators);

		public bool MoveNext() {
			if (_fromEnd) return MoveBack();
			else return MoveForward();
		}


		private bool MoveForward() {
			if (_curPos >= _string.Length) return false;
			var (sep, sepIdx, sepLen) = FindNextSeparator(_curPos);
			if (sep == null) {
				Current = _string.Slice(_curPos);
				_curPos = _string.Length;
				return true;
			}
			else if (_showSep == ShowSeparator.Before) {
				var (_, nextSepIdx, _) = FindNextSeparator(sepIdx + sepLen);
				var segLen = nextSepIdx == -1 ? _string.Length : (nextSepIdx - _curPos);
				Current = _string.Slice(_curPos, segLen);
				_curPos = nextSepIdx == -1 ? _string.Length : nextSepIdx;
				return true;
			}
			else if (_showSep == ShowSeparator.After) {
				Current = _string.Slice(_curPos, sepIdx + sepLen);
				_curPos = sepIdx + sepLen;
			}
			else { // ShowSeparator.Never
				Current = _string.Slice(_curPos, sepIdx);
				_curPos = sepIdx + sepLen;
			}
			return true;
		}

		public bool MoveBack() {
			if (_curPos <= 0) return false;
			var (sep, sepIdx, sepLen) = FindPrevSeparator(_curPos);
			if (sep == null) {
				Current = _string.Slice(0, _curPos);
				_curPos = 0;
				return true;
			}
			else if (_showSep == ShowSeparator.Before) {
				var (_, prevSepIdx, _) = FindPrevSeparator(sepIdx);
				var start = prevSepIdx == -1 ? 0 : prevSepIdx + sepLen;
				Current = _string.Slice(start, _curPos - start);
				_curPos = start;
				return true;
			}
			else if (_showSep == ShowSeparator.After) {
				Current = _string.Slice(sepIdx, _curPos - sepIdx);
				_curPos = sepIdx;
				return true;
			}
			else { // ShowSeparator.Never
				Current = _string.Slice(sepIdx + sepLen, _curPos - (sepIdx + sepLen));
				_curPos = sepIdx;
				return true;
			}
		}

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

		private (string sep, int index, int length) FindPrevSeparator(int startIndex) {
			if (startIndex <= 0) return (null, -1, -1);
			string separator = null;
			int separatorMaxIndex = -1;
			int separatorLength = 0;
			foreach (var sep in _separators) {
				int relativeSepIndex = _string.Slice(0, startIndex).LastIndexOf(sep.AsSpan());
				if (relativeSepIndex != -1 && relativeSepIndex > separatorMaxIndex) {
					separator = sep;
					separatorMaxIndex = relativeSepIndex;
					separatorLength = sep.Length;
				}
			}
			return (separator, separatorMaxIndex, separatorLength);
		}

		public enum ShowSeparator {
			Never = 0,
			Before = -1,
			After = 1
		}
	}
}
