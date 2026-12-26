using System.Buffers;
using System.Globalization;
using System.Text;

namespace System.Text.Json
{
    /// <summary>
    /// 零堆分配（深度 &lt;= 64）的容器类型位栈（1 = Object，0 = Array），超过 64 层时按需扩展数组。
    /// </summary>
    internal struct BitStack
    {
        private const int AllocationFreeMaxDepth = sizeof(ulong) * 8;
        private const int DefaultInitialArraySize = 2;

        private int[] _array;
        private ulong _allocationFreeContainerStack;
        private int _currentDepth;

        public int CurrentDepth => _currentDepth;

        public void PushTrue()
        {
            if (_currentDepth < AllocationFreeMaxDepth)
            {
                _allocationFreeContainerStack = (_allocationFreeContainerStack << 1) | 1UL;
            }
            else
            {
                PushToArray(true);
            }
            _currentDepth++;
        }

        public void PushFalse()
        {
            if (_currentDepth < AllocationFreeMaxDepth)
            {
                _allocationFreeContainerStack <<= 1;
            }
            else
            {
                PushToArray(false);
            }
            _currentDepth++;
        }

        private void PushToArray(bool value)
        {
            int index = _currentDepth - AllocationFreeMaxDepth;
            int elementIndex = index >> 5;
            int bitOffset = index & 31;

            if (_array == null)
            {
                _array = new int[DefaultInitialArraySize];
            }
            else if (elementIndex >= _array.Length)
            {
                int newLen = _array.Length * 2;
                while (newLen <= elementIndex) newLen *= 2;
                int[] next = new int[newLen];
                Array.Copy(_array, 0, next, 0, _array.Length);
                _array = next;
            }

            if (value)
                _array[elementIndex] |= (1 << bitOffset);
            else
                _array[elementIndex] &= ~(1 << bitOffset);
        }

        /// <summary>
        /// 弹出当前容器并返回弹出后栈顶（外层容器）是否为 Object（深度归零时返回 false）。
        /// </summary>
        public bool Pop()
        {
            _currentDepth--;
            if (_currentDepth < AllocationFreeMaxDepth)
            {
                _allocationFreeContainerStack >>= 1;
                return _currentDepth > 0 && (_allocationFreeContainerStack & 1UL) != 0UL;
            }
            else
            {
                // 当前顶部仍在扩展数组或刚好回退到 inline 第 63 位
                if (_currentDepth == AllocationFreeMaxDepth)
                {
                    return (_allocationFreeContainerStack & 1UL) != 0UL;
                }
                int topIndex = _currentDepth - 1 - AllocationFreeMaxDepth;
                return (_array[topIndex >> 5] & (1 << (topIndex & 31))) != 0;
            }
        }

        public bool PeekIsObject()
        {
            if (_currentDepth <= 0) return false;
            if (_currentDepth <= AllocationFreeMaxDepth)
                return (_allocationFreeContainerStack & 1UL) != 0UL;
            int topIndex = _currentDepth - 1 - AllocationFreeMaxDepth;
            return (_array[topIndex >> 5] & (1 << (topIndex & 31))) != 0;
        }

        public BitStack Clone()
        {
            BitStack copy = this;
            if (_array != null)
            {
                copy._array = new int[_array.Length];
                Array.Copy(_array, 0, copy._array, 0, _array.Length);
            }
            return copy;
        }
    }

    /// <summary>
    /// 保存 Utf8JsonReader 跨分块（isFinalBlock: false）恢复所需的不可变状态快照。
    /// </summary>
    public readonly struct JsonReaderState
    {
        internal readonly long _lineNumber;
        internal readonly long _bytePositionInLine;
        internal readonly bool _inObject;
        internal readonly bool _isNotPrimitive;
        internal readonly bool _valueIsEscaped;
        internal readonly bool _trailingCommaBeforeComment;
        internal readonly bool _expectColon;
        internal readonly JsonTokenType _tokenType;
        internal readonly JsonTokenType _previousTokenType;
        internal readonly JsonReaderOptions _readerOptions;
        internal readonly BitStack _bitStack;

        public JsonReaderState(JsonReaderOptions options = default)
        {
            _lineNumber = 0;
            _bytePositionInLine = 0;
            _inObject = false;
            _isNotPrimitive = false;
            _valueIsEscaped = false;
            _trailingCommaBeforeComment = false;
            _expectColon = false;
            _tokenType = JsonTokenType.None;
            _previousTokenType = JsonTokenType.None;
            _readerOptions = options;
            _bitStack = default;
        }

        internal JsonReaderState(
            long lineNumber,
            long bytePositionInLine,
            bool inObject,
            bool isNotPrimitive,
            bool valueIsEscaped,
            bool trailingCommaBeforeComment,
            bool expectColon,
            JsonTokenType tokenType,
            JsonTokenType previousTokenType,
            JsonReaderOptions readerOptions,
            BitStack bitStack)
        {
            _lineNumber = lineNumber;
            _bytePositionInLine = bytePositionInLine;
            _inObject = inObject;
            _isNotPrimitive = isNotPrimitive;
            _valueIsEscaped = valueIsEscaped;
            _trailingCommaBeforeComment = trailingCommaBeforeComment;
            _expectColon = expectColon;
            _tokenType = tokenType;
            _previousTokenType = previousTokenType;
            _readerOptions = readerOptions;
            _bitStack = bitStack;
        }

        public JsonReaderOptions Options => _readerOptions;
    }

    /// <summary>
    /// 高性能零分配只进 UTF-8 JSON 流式词法/语法分析器（对齐 .NET 11 RFC 8259 与分块/多段 ReadOnlySequence&lt;byte&gt; 语义）。
    /// </summary>
    public ref struct Utf8JsonReader
    {
        private const int DefaultMaxDepth = 64;

        private ReadOnlySpan<byte> _buffer;
        private readonly bool _isFinalBlock;
        private readonly bool _isInputSequence;
        private readonly bool _isMultiSegment;

        private ReadOnlySequence<byte> _sequence;
        private SequencePosition _currentPosition;
        private SequencePosition _nextPosition;
        private bool _isLastSegment;

        private int _consumed;
        private long _totalConsumed;
        private long _lineNumber;
        private long _bytePositionInLine;
        private long _tokenStartIndex;

        private JsonTokenType _tokenType;
        private JsonTokenType _previousTokenType;
        private JsonReaderOptions _readerOptions;
        private BitStack _bitStack;

        private bool _inObject;
        private bool _isNotPrimitive;
        private bool _trailingCommaBeforeComment;
        private bool _expectColon;
        private bool _valueIsEscaped;
        private bool _hasValueSequence;

        private ReadOnlySpan<byte> _valueSpan;
        private ReadOnlySequence<byte> _valueSequence;

        public Utf8JsonReader(ReadOnlySpan<byte> jsonData, bool isFinalBlock, JsonReaderState state)
        {
            _buffer = jsonData;
            _isFinalBlock = isFinalBlock;
            _isInputSequence = false;
            _isMultiSegment = false;
            _sequence = default;
            _currentPosition = default;
            _nextPosition = default;
            _isLastSegment = true;

            _consumed = 0;
            _totalConsumed = 0;
            _lineNumber = state._lineNumber;
            _bytePositionInLine = state._bytePositionInLine;
            _tokenStartIndex = 0;

            _tokenType = state._tokenType;
            _previousTokenType = state._previousTokenType;
            _readerOptions = state._readerOptions;
            if (_readerOptions.MaxDepth == 0)
            {
                _readerOptions.MaxDepth = DefaultMaxDepth;
            }
            _bitStack = state._bitStack.Clone();

            _inObject = state._inObject;
            _isNotPrimitive = state._isNotPrimitive;
            _trailingCommaBeforeComment = state._trailingCommaBeforeComment;
            _expectColon = state._expectColon;
            _valueIsEscaped = false;
            _hasValueSequence = false;
            _valueSpan = ReadOnlySpan<byte>.Empty;
            _valueSequence = ReadOnlySequence<byte>.Empty;
        }

        public Utf8JsonReader(ReadOnlySpan<byte> jsonData, JsonReaderOptions options = default)
            : this(jsonData, isFinalBlock: true, new JsonReaderState(options))
        {
        }

        public Utf8JsonReader(ReadOnlySequence<byte> jsonData, bool isFinalBlock, JsonReaderState state)
        {
            _isFinalBlock = isFinalBlock;
            _isInputSequence = true;
            _sequence = jsonData;
            _consumed = 0;
            _totalConsumed = 0;
            _lineNumber = state._lineNumber;
            _bytePositionInLine = state._bytePositionInLine;
            _tokenStartIndex = 0;

            _tokenType = state._tokenType;
            _previousTokenType = state._previousTokenType;
            _readerOptions = state._readerOptions;
            if (_readerOptions.MaxDepth == 0)
            {
                _readerOptions.MaxDepth = DefaultMaxDepth;
            }
            _bitStack = state._bitStack.Clone();

            _inObject = state._inObject;
            _isNotPrimitive = state._isNotPrimitive;
            _trailingCommaBeforeComment = state._trailingCommaBeforeComment;
            _expectColon = state._expectColon;
            _valueIsEscaped = false;
            _hasValueSequence = false;
            _valueSpan = ReadOnlySpan<byte>.Empty;
            _valueSequence = ReadOnlySequence<byte>.Empty;

            if (jsonData.IsSingleSegment)
            {
                _isMultiSegment = false;
                _buffer = jsonData.FirstSpan;
                _currentPosition = jsonData.Start;
                _nextPosition = jsonData.End;
                _isLastSegment = true;
            }
            else
            {
                _isMultiSegment = true;
                _currentPosition = jsonData.Start;
                _nextPosition = _currentPosition;
                ReadOnlyMemory<byte> mem;
                if (jsonData.TryGet(ref _nextPosition, out mem, advance: true))
                {
                    _buffer = mem.Span;
                    _isLastSegment = _nextPosition.GetObject() == null;
                }
                else
                {
                    _buffer = ReadOnlySpan<byte>.Empty;
                    _isLastSegment = true;
                }
            }
        }

        public Utf8JsonReader(ReadOnlySequence<byte> jsonData, JsonReaderOptions options = default)
            : this(jsonData, isFinalBlock: true, new JsonReaderState(options))
        {
        }

        public JsonTokenType TokenType => _tokenType;

        public int CurrentDepth
        {
            get
            {
                int depth = _bitStack.CurrentDepth;
                if (_tokenType == JsonTokenType.StartArray || _tokenType == JsonTokenType.StartObject)
                {
                    depth--;
                }
                return depth;
            }
        }

        public long BytesConsumed => _totalConsumed + _consumed;
        public long TokenStartIndex => _tokenStartIndex;
        public ReadOnlySpan<byte> ValueSpan => _valueSpan;
        public ReadOnlySequence<byte> ValueSequence => _valueSequence;
        public bool HasValueSequence => _hasValueSequence;
        public bool IsFinalBlock => _isFinalBlock;
        public bool ValueIsEscaped => _valueIsEscaped;

        public SequencePosition Position
        {
            get
            {
                if (!_isInputSequence) return default;
                if (!_isMultiSegment) return _sequence.GetPosition(_consumed);
                return _sequence.GetPosition(_consumed, _currentPosition);
            }
        }

        public JsonReaderState CurrentState => new JsonReaderState(
            _lineNumber,
            _bytePositionInLine,
            _inObject,
            _isNotPrimitive,
            _valueIsEscaped,
            _trailingCommaBeforeComment,
            _expectColon,
            _tokenType,
            _previousTokenType,
            _readerOptions,
            _bitStack.Clone());

        private bool IsLastSpan => _isFinalBlock && (!_isMultiSegment || _isLastSegment);

        // =========================================================================
        // 多段流推进与字节访问原语
        // =========================================================================

        private bool HasMoreData()
        {
            if (_consumed < _buffer.Length) return true;
            if (!_isMultiSegment) return false;
            return AdvanceToNextNonEmptySegment();
        }

        private bool AdvanceToNextNonEmptySegment()
        {
            while (_consumed >= _buffer.Length)
            {
                if (_isLastSegment) return false;
                _totalConsumed += _buffer.Length;
                _consumed = 0;
                _currentPosition = _nextPosition;
                ReadOnlyMemory<byte> mem;
                if (!_sequence.TryGet(ref _nextPosition, out mem, advance: true))
                {
                    _buffer = ReadOnlySpan<byte>.Empty;
                    _isLastSegment = true;
                    return false;
                }
                _buffer = mem.Span;
                _isLastSegment = _nextPosition.GetObject() == null;
            }
            return true;
        }

        private byte PeekByte() => _buffer[_consumed];

        private void AdvanceByte()
        {
            byte b = _buffer[_consumed];
            _consumed++;
            if (b == (byte)'\n')
            {
                _lineNumber++;
                _bytePositionInLine = 0;
            }
            else
            {
                _bytePositionInLine++;
            }
        }

        private bool TryPeekNextByte(out byte value)
        {
            if (!HasMoreData())
            {
                value = 0;
                return false;
            }
            value = _buffer[_consumed];
            return true;
        }

        private SequencePosition GetCurrentSequencePosition()
        {
            if (!_isMultiSegment) return _sequence.GetPosition(_consumed);
            return _sequence.GetPosition(_consumed, _currentPosition);
        }

        private static string FormatOffendingByte(byte b)
            => b >= 0x20 && b < 0x7F ? $"'{(char)b}'" : $"'0x{b:X2}'";

        private void ThrowJsonException(string message)
        {
            throw new JsonException(message, null, _lineNumber, _bytePositionInLine);
        }

        private void ThrowJsonExceptionAndRestore(string message, in Utf8JsonReader restoreState)
        {
            long line = _lineNumber;
            long col = _bytePositionInLine;
            this = restoreState;
            throw new JsonException(message, null, line, col);
        }

        // =========================================================================
        // 主读取状态机
        // =========================================================================

        private void ClearValueOnFalse()
        {
            _hasValueSequence = false;
            _valueSpan = ReadOnlySpan<byte>.Empty;
            _valueSequence = ReadOnlySequence<byte>.Empty;
            _valueIsEscaped = false;
        }

        public bool Read()
        {
            bool ok = ReadDispatch();
            if (!ok)
            {
                ClearValueOnFalse();
            }
            return ok;
        }

        private bool ReadDispatch()
        {
            // 判断是否已读完顶层根值（处于根层级且已有非注释前驱 token）
            bool rootFinished = _bitStack.CurrentDepth == 0 && _previousTokenType != JsonTokenType.None;
            if (rootFinished)
            {
                if (!_readerOptions.AllowMultipleValues)
                {
                    return ReadTrailingTriviaAfterRoot();
                }
                // AllowMultipleValues：重置为新根值读取
                _previousTokenType = JsonTokenType.None;
                _isNotPrimitive = false;
                _inObject = false;
                _trailingCommaBeforeComment = false;
                _expectColon = false;
            }

            if (_previousTokenType == JsonTokenType.None)
            {
                return ReadFirstToken();
            }

            return ReadNextToken();
        }

        private bool ReadTrailingTriviaAfterRoot()
        {
            while (true)
            {
                SkipWhiteSpace();
                if (!HasMoreData())
                {
                    return false;
                }

                byte b = PeekByte();
                if (b == (byte)'/')
                {
                    Utf8JsonReader snapshot = this;
                    if (!HandleComment(out bool emittedComment))
                    {
                        this = snapshot;
                        return false;
                    }
                    if (emittedComment)
                        return true;
                    continue;
                }

                ThrowJsonException($"{FormatOffendingByte(b)} is invalid after a single JSON value. Expected end of data.");
                return false;
            }
        }

        private bool ReadFirstToken()
        {
            while (true)
            {
                SkipWhiteSpace();
                if (!HasMoreData())
                {
                    if (_isFinalBlock)
                    {
                        if (_readerOptions.AllowMultipleValues || _tokenType == JsonTokenType.Comment)
                        {
                            return false;
                        }
                        ThrowJsonException("The input does not contain any JSON tokens.");
                    }
                    return false;
                }

                Utf8JsonReader snapshot = this;
                byte first = PeekByte();
                if (first == (byte)'/')
                {
                    if (!HandleComment(out bool emittedComment))
                    {
                        this = snapshot;
                        return false;
                    }
                    if (emittedComment)
                        return true;
                    continue;
                }

                _tokenStartIndex = BytesConsumed;
                _valueIsEscaped = false;
                _hasValueSequence = false;
                _valueSequence = ReadOnlySequence<byte>.Empty;

                if (first == (byte)'{')
                {
                    if (_bitStack.CurrentDepth >= _readerOptions.MaxDepth)
                        ThrowJsonException("Maximum JSON depth exceeded.");
                    _bitStack.PushTrue();
                    _inObject = true;
                    _isNotPrimitive = true;
                    SetSingleByteToken(JsonTokenType.StartObject);
                    return true;
                }

                if (first == (byte)'[')
                {
                    if (_bitStack.CurrentDepth >= _readerOptions.MaxDepth)
                        ThrowJsonException("Maximum JSON depth exceeded.");
                    _bitStack.PushFalse();
                    _inObject = false;
                    _isNotPrimitive = true;
                    SetSingleByteToken(JsonTokenType.StartArray);
                    return true;
                }

                _isNotPrimitive = false;
                if (!ConsumeValue(first))
                {
                    this = snapshot;
                    return false;
                }
                return true;
            }
        }

        private bool ReadNextToken()
        {
            while (true)
            {
                SkipWhiteSpace();
                if (!HasMoreData())
                {
                    if (_isFinalBlock)
                        ThrowJsonException("Unexpected end of JSON.");
                    return false;
                }

                Utf8JsonReader snapshot = this;
                byte b = PeekByte();

                // 注释处理（可在任何 token 边界出现）
                if (b == (byte)'/')
                {
                    if (!HandleComment(out bool emittedComment))
                    {
                        this = snapshot;
                        return false;
                    }
                    if (emittedComment)
                        return true;
                    continue;
                }

                // 若在 PropertyName 后因为 CommentHandling.Allow 暂留了 ':'，此处先消费 ':'
                if (_expectColon)
                {
                    if (b != (byte)':')
                        ThrowJsonException("Expected ':' after property name.");
                    AdvanceByte();
                    _expectColon = false;
                    continue;
                }

                // 根据容器状态和前驱非注释 token 分派合法后继
                if (_previousTokenType == JsonTokenType.StartObject)
                {
                    if (b == (byte)'}')
                    {
                        EndObject();
                        return true;
                    }
                    if (!ConsumePropertyName(b))
                    {
                        this = snapshot;
                        return false;
                    }
                    return true;
                }

                if (_previousTokenType == JsonTokenType.StartArray)
                {
                    if (b == (byte)']')
                    {
                        EndArray();
                        return true;
                    }
                    if (!ConsumeValue(b))
                    {
                        this = snapshot;
                        return false;
                    }
                    return true;
                }

                if (_previousTokenType == JsonTokenType.PropertyName)
                {
                    if (!ConsumeValue(b))
                    {
                        this = snapshot;
                        return false;
                    }
                    return true;
                }

                // 此前读完了一个成员值（EndObject / EndArray / String / Number / True / False / Null）
                if (_trailingCommaBeforeComment)
                {
                    _trailingCommaBeforeComment = false;
                    if (_inObject)
                    {
                        if (b == (byte)'}')
                        {
                            if (!_readerOptions.AllowTrailingCommas)
                                ThrowJsonException("The JSON object contains a trailing comma at the end which is not supported in this mode.");
                            EndObject();
                            return true;
                        }
                        if (!ConsumePropertyName(b))
                        {
                            this = snapshot;
                            return false;
                        }
                        return true;
                    }
                    else
                    {
                        if (b == (byte)']')
                        {
                            if (!_readerOptions.AllowTrailingCommas)
                                ThrowJsonException("The JSON object contains a trailing comma at the end which is not supported in this mode.");
                            EndArray();
                            return true;
                        }
                        if (!ConsumeValue(b))
                        {
                            this = snapshot;
                            return false;
                        }
                        return true;
                    }
                }

                if (b == (byte)',')
                {
                    AdvanceByte();
                    // 跳过逗号后空白与注释
                    while (true)
                    {
                        SkipWhiteSpace();
                        if (!HasMoreData())
                        {
                            if (_isFinalBlock)
                                ThrowJsonException("Unexpected end of JSON after comma.");
                            this = snapshot;
                            return false;
                        }
                        b = PeekByte();
                        if (b == (byte)'/')
                        {
                            if (!HandleComment(out bool emittedComment))
                            {
                                this = snapshot;
                                return false;
                            }
                            if (emittedComment)
                            {
                                _trailingCommaBeforeComment = true;
                                return true;
                            }
                            continue;
                        }
                        break;
                    }

                    if (_inObject)
                    {
                        if (b == (byte)'}')
                        {
                            if (!_readerOptions.AllowTrailingCommas)
                                ThrowJsonException("The JSON object contains a trailing comma at the end which is not supported in this mode.");
                            EndObject();
                            return true;
                        }
                        if (!ConsumePropertyName(b))
                        {
                            this = snapshot;
                            return false;
                        }
                        return true;
                    }
                    else
                    {
                        if (b == (byte)']')
                        {
                            if (!_readerOptions.AllowTrailingCommas)
                                ThrowJsonException("The JSON object contains a trailing comma at the end which is not supported in this mode.");
                            EndArray();
                            return true;
                        }
                        if (!ConsumeValue(b))
                        {
                            this = snapshot;
                            return false;
                        }
                        return true;
                    }
                }

                if (b == (byte)'}')
                {
                    if (!_inObject)
                        ThrowJsonException("Unexpected '}' inside JSON array.");
                    EndObject();
                    return true;
                }

                if (b == (byte)']')
                {
                    if (_inObject)
                        ThrowJsonException("Unexpected ']' inside JSON object.");
                    EndArray();
                    return true;
                }

                ThrowJsonException("Expected ',' or closing container delimiter.");
                return false;
            }
        }

        private void SetSingleByteToken(JsonTokenType type)
        {
            _tokenStartIndex = BytesConsumed;
            _valueSpan = _buffer.Slice(_consumed, 1);
            _valueSequence = ReadOnlySequence<byte>.Empty;
            _hasValueSequence = false;
            _valueIsEscaped = false;
            AdvanceByte();
            _tokenType = type;
            _previousTokenType = type;
        }

        private void EndObject()
        {
            _inObject = _bitStack.Pop();
            SetSingleByteToken(JsonTokenType.EndObject);
        }

        private void EndArray()
        {
            _inObject = _bitStack.Pop();
            SetSingleByteToken(JsonTokenType.EndArray);
        }

        private bool ConsumePropertyName(byte first)
        {
            if (first != (byte)'"')
            {
                ThrowJsonException("Expected property name starting with '\"'.");
                return false;
            }

            if (!ConsumeStringCore(JsonTokenType.PropertyName))
                return false;

            // 消费属性名后的空白和 ':'（允许空白与注释）
            while (true)
            {
                SkipWhiteSpace();
                if (!HasMoreData())
                {
                    if (_isFinalBlock)
                        ThrowJsonException("Expected ':' after property name.");
                    return false;
                }

                byte next = PeekByte();
                if (next == (byte)':')
                {
                    AdvanceByte();
                    _expectColon = false;
                    return true;
                }

                if (next == (byte)'/')
                {
                    if (_readerOptions.CommentHandling == JsonCommentHandling.Disallow)
                    {
                        ThrowJsonException("Comments are not allowed.");
                        return false;
                    }
                    if (_readerOptions.CommentHandling == JsonCommentHandling.Allow)
                    {
                        // 先返回 PropertyName，下次 Read 再返回注释并消费 ':'
                        _expectColon = true;
                        return true;
                    }
                    // CommentHandling.Skip：直接跳过注释再继续寻找 ':'
                    if (!HandleComment(out _))
                        return false;
                    continue;
                }

                ThrowJsonException("Expected ':' after property name.");
                return false;
            }
        }

        private bool ConsumeValue(byte first)
        {
            _tokenStartIndex = BytesConsumed;
            _valueIsEscaped = false;
            _hasValueSequence = false;
            _valueSequence = ReadOnlySequence<byte>.Empty;

            switch (first)
            {
                case (byte)'{':
                    if (_bitStack.CurrentDepth >= _readerOptions.MaxDepth)
                        ThrowJsonException("Maximum JSON depth exceeded.");
                    _bitStack.PushTrue();
                    _inObject = true;
                    SetSingleByteToken(JsonTokenType.StartObject);
                    return true;

                case (byte)'[':
                    if (_bitStack.CurrentDepth >= _readerOptions.MaxDepth)
                        ThrowJsonException("Maximum JSON depth exceeded.");
                    _bitStack.PushFalse();
                    _inObject = false;
                    SetSingleByteToken(JsonTokenType.StartArray);
                    return true;

                case (byte)'"':
                    return ConsumeStringCore(JsonTokenType.String);

                case (byte)'t':
                    return ConsumeLiteral("true"u8, JsonTokenType.True);

                case (byte)'f':
                    return ConsumeLiteral("false"u8, JsonTokenType.False);

                case (byte)'n':
                    return ConsumeLiteral("null"u8, JsonTokenType.Null);

                default:
                    if (first == (byte)'-' || (first >= (byte)'0' && first <= (byte)'9'))
                        return ConsumeNumber();
                    ThrowJsonException($"{FormatOffendingByte(first)} is an invalid start of a value.");
                    return false;
            }
        }

        // =========================================================================
        // 空白与注释
        // =========================================================================

        private void SkipWhiteSpace()
        {
            while (HasMoreData())
            {
                byte b = _buffer[_consumed];
                if (b == (byte)' ' || b == (byte)'\t' || b == (byte)'\r')
                {
                    _consumed++;
                    _bytePositionInLine++;
                }
                else if (b == (byte)'\n')
                {
                    _consumed++;
                    _lineNumber++;
                    _bytePositionInLine = 0;
                }
                else
                {
                    return;
                }
            }
        }

        private bool HandleComment(out bool emittedComment)
        {
            emittedComment = false;
            JsonCommentHandling handling = _readerOptions.CommentHandling;
            if (handling == JsonCommentHandling.Disallow)
            {
                ThrowJsonException("Comments are not allowed.");
                return false;
            }

            long commentTokenStart = BytesConsumed;
            AdvanceByte(); // '/'

            if (!HasMoreData())
            {
                if (_isFinalBlock)
                    ThrowJsonException("Invalid comment start.");
                return false;
            }

            byte second = PeekByte();
            if (second == (byte)'/')
            {
                AdvanceByte(); // 第二个 '/'
                return ConsumeSingleLineComment(commentTokenStart, handling == JsonCommentHandling.Allow, out emittedComment);
            }
            if (second == (byte)'*')
            {
                AdvanceByte(); // '*'
                return ConsumeMultiLineComment(commentTokenStart, handling == JsonCommentHandling.Allow, out emittedComment);
            }

            ThrowJsonException("Invalid comment start.");
            return false;
        }

        private bool ConsumeSingleLineComment(long commentTokenStart, bool emit, out bool emittedComment)
        {
            emittedComment = false;
            int startSegConsumed = _consumed;
            long startTotal = _totalConsumed;
            SequencePosition startSeqPos = _isMultiSegment ? GetCurrentSequencePosition() : default;
            ReadOnlySpan<byte> startSpan = _buffer;

            int endSegConsumed = _consumed;
            long endTotal = _totalConsumed;
            SequencePosition endSeqPos = default;
            bool endedWithNewLine = false;

            while (true)
            {
                if (!HasMoreData())
                {
                    if (!_isFinalBlock)
                        return false;
                    endSegConsumed = _consumed;
                    endTotal = _totalConsumed;
                    if (_isMultiSegment) endSeqPos = GetCurrentSequencePosition();
                    break;
                }

                byte b = PeekByte();
                if (b == 0xE2)
                {
                    // 拒绝非标准 Unicode 行分隔符 \u2028 (E2 80 A8) 与 \u2029 (E2 80 A9)
                    AdvanceByte();
                    if (!HasMoreData())
                    {
                        if (!_isFinalBlock) return false;
                        endSegConsumed = _consumed;
                        endTotal = _totalConsumed;
                        if (_isMultiSegment) endSeqPos = GetCurrentSequencePosition();
                        break;
                    }
                    byte b1 = PeekByte();
                    if (b1 == 0x80)
                    {
                        AdvanceByte();
                        if (!HasMoreData())
                        {
                            if (!_isFinalBlock) return false;
                            endSegConsumed = _consumed;
                            endTotal = _totalConsumed;
                            if (_isMultiSegment) endSeqPos = GetCurrentSequencePosition();
                            break;
                        }
                        byte b2 = PeekByte();
                        if (b2 == 0xA8 || b2 == 0xA9)
                        {
                            ThrowJsonException("Non-standard line separator (U+2028/U+2029) is not allowed in single-line comments.");
                            return false;
                        }
                    }
                    continue;
                }
                if (b == (byte)'\n' || b == (byte)'\r')
                {
                    endSegConsumed = _consumed;
                    endTotal = _totalConsumed;
                    if (_isMultiSegment) endSeqPos = GetCurrentSequencePosition();
                    endedWithNewLine = true;
                    // 单行注释消费行尾换行符（\r\n、\n 或独立 \r）
                    if (b == (byte)'\r')
                    {
                        AdvanceByte();
                        if (!HasMoreData() && !_isFinalBlock)
                        {
                            return false;
                        }
                        if (HasMoreData() && PeekByte() == (byte)'\n')
                        {
                            AdvanceByte();
                        }
                        else
                        {
                            _lineNumber++;
                            _bytePositionInLine = 0;
                        }
                    }
                    else
                    {
                        AdvanceByte(); // '\n' 已在 AdvanceByte 中递增 _lineNumber
                    }
                    break;
                }
                AdvanceByte();
            }

            if (emit)
            {
                _ = endedWithNewLine;
                _tokenStartIndex = commentTokenStart;
                _valueIsEscaped = false;
                if (endTotal == startTotal)
                {
                    _hasValueSequence = false;
                    _valueSpan = startSpan.Slice(startSegConsumed, endSegConsumed - startSegConsumed);
                    _valueSequence = ReadOnlySequence<byte>.Empty;
                }
                else
                {
                    _hasValueSequence = true;
                    _valueSpan = ReadOnlySpan<byte>.Empty;
                    _valueSequence = _sequence.Slice(startSeqPos, endSeqPos);
                }
                _tokenType = JsonTokenType.Comment;
                emittedComment = true;
            }

            return true;
        }

        private bool ConsumeMultiLineComment(long commentTokenStart, bool emit, out bool emittedComment)
        {
            emittedComment = false;
            int startSegConsumed = _consumed;
            long startTotal = _totalConsumed;
            SequencePosition startSeqPos = _isMultiSegment ? GetCurrentSequencePosition() : default;
            ReadOnlySpan<byte> startSpan = _buffer;

            while (true)
            {
                if (!HasMoreData())
                {
                    if (_isFinalBlock)
                        ThrowJsonException("Unterminated multi-line comment.");
                    return false;
                }

                byte b = PeekByte();
                if (b == (byte)'*')
                {
                    int endSegConsumed = _consumed;
                    long endTotal = _totalConsumed;
                    SequencePosition endSeqPos = _isMultiSegment ? GetCurrentSequencePosition() : default;

                    AdvanceByte(); // '*'
                    if (!HasMoreData())
                    {
                        if (_isFinalBlock)
                            ThrowJsonException("Unterminated multi-line comment.");
                        return false;
                    }

                    if (PeekByte() == (byte)'/')
                    {
                        AdvanceByte(); // '/'
                        if (emit)
                        {
                            _tokenStartIndex = commentTokenStart;
                            _valueIsEscaped = false;
                            if (endTotal == startTotal)
                            {
                                _hasValueSequence = false;
                                _valueSpan = startSpan.Slice(startSegConsumed, endSegConsumed - startSegConsumed);
                                _valueSequence = ReadOnlySequence<byte>.Empty;
                            }
                            else
                            {
                                _hasValueSequence = true;
                                _valueSpan = ReadOnlySpan<byte>.Empty;
                                _valueSequence = _sequence.Slice(startSeqPos, endSeqPos);
                            }
                            _tokenType = JsonTokenType.Comment;
                            emittedComment = true;
                        }
                        return true;
                    }
                    continue;
                }

                AdvanceByte();
            }
        }

        // =========================================================================
        // 字符串扫描（RFC 8259 严格转义与控制字符校验）
        // =========================================================================

        private bool ConsumeStringCore(JsonTokenType tokenType)
        {
            Utf8JsonReader tokenSnapshot = this;
            long openQuoteIndex = BytesConsumed;
            long openQuoteTotal = _totalConsumed;
            AdvanceByte(); // 消费开引号 '"'

            int contentStartInSeg = _consumed;
            long contentStartTotal = _totalConsumed;
            SequencePosition contentStartPos = _isMultiSegment ? GetCurrentSequencePosition() : default;
            ReadOnlySpan<byte> contentStartSpan = _buffer;
            bool escaped = false;

            while (true)
            {
                if (!HasMoreData())
                {
                    if (_isFinalBlock)
                        ThrowJsonExceptionAndRestore("Expected end of string, but instead reached end of data.", in tokenSnapshot);
                    return false;
                }

                byte b = PeekByte();
                if (b == (byte)'"')
                {
                    int contentEndInSeg = _consumed;
                    long contentEndTotal = _totalConsumed;
                    SequencePosition contentEndPos = _isMultiSegment ? GetCurrentSequencePosition() : default;

                    AdvanceByte(); // 消费闭引号 '"'

                    _tokenStartIndex = openQuoteIndex;
                    _valueIsEscaped = escaped;
                    // 若字符串（含引号或内容）跨段，则按 .NET 语义标记 HasValueSequence = true
                    bool crossedSegments = _isMultiSegment && (contentEndTotal != contentStartTotal || contentEndTotal != openQuoteTotal);
                    if (!crossedSegments)
                    {
                        _hasValueSequence = false;
                        _valueSpan = contentStartSpan.Slice(contentStartInSeg, contentEndInSeg - contentStartInSeg);
                        _valueSequence = ReadOnlySequence<byte>.Empty;
                    }
                    else
                    {
                        _hasValueSequence = true;
                        _valueSpan = ReadOnlySpan<byte>.Empty;
                        _valueSequence = _sequence.Slice(contentStartPos, contentEndPos);
                    }
                    _tokenType = tokenType;
                    _previousTokenType = tokenType;
                    return true;
                }

                if (b == (byte)'\\')
                {
                    escaped = true;
                    AdvanceByte(); // '\'
                    if (!HasMoreData())
                    {
                        if (_isFinalBlock)
                            ThrowJsonExceptionAndRestore("Expected end of string, but instead reached end of data.", in tokenSnapshot);
                        return false;
                    }

                    byte esc = PeekByte();
                    switch (esc)
                    {
                        case (byte)'"':
                        case (byte)'\\':
                        case (byte)'/':
                        case (byte)'b':
                        case (byte)'f':
                        case (byte)'n':
                        case (byte)'r':
                        case (byte)'t':
                            AdvanceByte();
                            break;
                        case (byte)'u':
                            AdvanceByte();
                            for (int h = 0; h < 4; h++)
                            {
                                if (!HasMoreData())
                                {
                                    if (_isFinalBlock)
                                        ThrowJsonExceptionAndRestore("Incomplete \\u escape sequence.", in tokenSnapshot);
                                    return false;
                                }
                                byte hx = PeekByte();
                                if (!IsHexDigit(hx))
                                    ThrowJsonExceptionAndRestore($"{FormatOffendingByte(hx)} is not a hex digit following '\\u' within a JSON string.", in tokenSnapshot);
                                AdvanceByte();
                            }
                            break;
                        default:
                            ThrowJsonExceptionAndRestore($"{FormatOffendingByte(esc)} is invalid escapable character within a JSON string.", in tokenSnapshot);
                            return false;
                    }
                    continue;
                }

                if (b < 0x20)
                {
                    ThrowJsonExceptionAndRestore($"{FormatOffendingByte(b)} is invalid within a JSON string.", in tokenSnapshot);
                    return false;
                }

                AdvanceByte();
            }
        }

        // =========================================================================
        // 字面量（true / false / null）与 RFC 8259 数字扫描
        // =========================================================================

        private static bool IsDelimiter(byte b)
            => b == (byte)' ' || b == (byte)'\t' || b == (byte)'\r' || b == (byte)'\n'
            || b == (byte)',' || b == (byte)'}' || b == (byte)']' || b == (byte)'/';

        private bool IsValidTokenTerminator(byte b)
        {
            if (IsDelimiter(b)) return true;
            if (_readerOptions.AllowMultipleValues && _bitStack.CurrentDepth == 0)
            {
                if (b == (byte)'{' || b == (byte)'[' || b == (byte)'"')
                    return true;
            }
            return false;
        }

        private bool ConsumeLiteral(ReadOnlySpan<byte> literal, JsonTokenType tokenType)
        {
            long tokenStart = BytesConsumed;
            int startSegConsumed = _consumed;
            long startTotal = _totalConsumed;
            SequencePosition startSeqPos = _isMultiSegment ? GetCurrentSequencePosition() : default;
            ReadOnlySpan<byte> startSpan = _buffer;

            for (int i = 0; i < literal.Length; i++)
            {
                if (!HasMoreData())
                {
                    if (_isFinalBlock)
                        ThrowJsonException("Unexpected end of JSON literal.");
                    return false;
                }
                if (PeekByte() != literal[i])
                {
                    ThrowJsonException("Invalid JSON literal.");
                    return false;
                }
                AdvanceByte();
            }

            // 在检查分隔符之前记录字面量真实结束位置，避免跨段预读分隔符误判 HasValueSequence
            int endSegConsumed = _consumed;
            long endTotal = _totalConsumed;
            SequencePosition endSeqPos = _isMultiSegment ? GetCurrentSequencePosition() : default;

            // 校验后续分隔符（例如防止 true123）
            if (HasMoreData())
            {
                byte next = PeekByte();
                if (!IsValidTokenTerminator(next))
                {
                    ThrowJsonException("Invalid character after JSON literal.");
                    return false;
                }
            }

            _tokenStartIndex = tokenStart;
            _valueIsEscaped = false;
            if (endTotal == startTotal)
            {
                _hasValueSequence = false;
                _valueSpan = startSpan.Slice(startSegConsumed, endSegConsumed - startSegConsumed);
                _valueSequence = ReadOnlySequence<byte>.Empty;
            }
            else
            {
                _hasValueSequence = true;
                _valueSpan = ReadOnlySpan<byte>.Empty;
                _valueSequence = _sequence.Slice(startSeqPos, endSeqPos);
            }
            _tokenType = tokenType;
            _previousTokenType = tokenType;
            return true;
        }

        private bool ConsumeNumber()
        {
            Utf8JsonReader tokenSnapshot = this;
            long tokenStart = BytesConsumed;
            int startSegConsumed = _consumed;
            long startTotal = _totalConsumed;
            SequencePosition startSeqPos = _isMultiSegment ? GetCurrentSequencePosition() : default;
            ReadOnlySpan<byte> startSpan = _buffer;

            // 可选负号
            if (PeekByte() == (byte)'-')
            {
                AdvanceByte();
                if (!HasMoreData())
                {
                    if (_isFinalBlock)
                        ThrowJsonExceptionAndRestore("Expected a digit, but instead reached end of data.", in tokenSnapshot);
                    return false;
                }
            }

            byte b = PeekByte();
            if (b == (byte)'0')
            {
                AdvanceByte();
                // 前导 0 后不能紧跟数字（如 01）
                if (HasMoreData())
                {
                    byte next = PeekByte();
                    if (next >= (byte)'0' && next <= (byte)'9')
                    {
                        ThrowJsonExceptionAndRestore($"{FormatOffendingByte(next)} is invalid after a leading zero in a JSON number.", in tokenSnapshot);
                        return false;
                    }
                }
            }
            else if (b >= (byte)'1' && b <= (byte)'9')
            {
                AdvanceByte();
                while (HasMoreData())
                {
                    byte d = PeekByte();
                    if (d >= (byte)'0' && d <= (byte)'9')
                        AdvanceByte();
                    else
                        break;
                }
            }
            else
            {
                ThrowJsonExceptionAndRestore($"{FormatOffendingByte(b)} is invalid within a number, immediately after a sign character ('-' or '+').", in tokenSnapshot);
                return false;
            }

            // 可选小数部分
            if (HasMoreData() && PeekByte() == (byte)'.')
            {
                AdvanceByte();
                if (!HasMoreData())
                {
                    if (_isFinalBlock)
                        ThrowJsonExceptionAndRestore("Expected a digit after decimal point, but instead reached end of data.", in tokenSnapshot);
                    return false;
                }
                byte fracFirst = PeekByte();
                if (fracFirst < (byte)'0' || fracFirst > (byte)'9')
                {
                    ThrowJsonExceptionAndRestore($"{FormatOffendingByte(fracFirst)} is invalid within a number, immediately after a decimal point ('.').", in tokenSnapshot);
                    return false;
                }
                AdvanceByte();
                while (HasMoreData())
                {
                    byte d = PeekByte();
                    if (d >= (byte)'0' && d <= (byte)'9')
                        AdvanceByte();
                    else
                        break;
                }
            }

            // 可选指数部分
            if (HasMoreData() && (PeekByte() == (byte)'e' || PeekByte() == (byte)'E'))
            {
                AdvanceByte();
                if (!HasMoreData())
                {
                    if (_isFinalBlock)
                        ThrowJsonExceptionAndRestore("Expected exponent in JSON number, but instead reached end of data.", in tokenSnapshot);
                    return false;
                }
                byte expSign = PeekByte();
                if (expSign == (byte)'+' || expSign == (byte)'-')
                {
                    AdvanceByte();
                    if (!HasMoreData())
                    {
                        if (_isFinalBlock)
                            ThrowJsonExceptionAndRestore("Expected exponent digit in JSON number, but instead reached end of data.", in tokenSnapshot);
                        return false;
                    }
                }
                byte expFirst = PeekByte();
                if (expFirst < (byte)'0' || expFirst > (byte)'9')
                {
                    ThrowJsonExceptionAndRestore($"{FormatOffendingByte(expFirst)} is invalid within a number, immediately after a sign or 'e'/'E'.", in tokenSnapshot);
                    return false;
                }
                AdvanceByte();
                while (HasMoreData())
                {
                    byte d = PeekByte();
                    if (d >= (byte)'0' && d <= (byte)'9')
                        AdvanceByte();
                    else
                        break;
                }
            }

            // 在检查分隔符之前记录数字真实结束位置，避免跨段预读分隔符误判 HasValueSequence
            int numEndSegConsumed = _consumed;
            long numEndTotal = _totalConsumed;
            SequencePosition numEndSeqPos = _isMultiSegment ? GetCurrentSequencePosition() : default;

            // 数字必须由分隔符或最终块 EOF 终止
            if (HasMoreData())
            {
                byte term = PeekByte();
                if (!IsValidTokenTerminator(term))
                {
                    ThrowJsonExceptionAndRestore($"{FormatOffendingByte(term)} is an invalid end of a number.", in tokenSnapshot);
                    return false;
                }
            }
            else if (!_isFinalBlock)
            {
                // 非最终块末尾数字尚未遇到分隔符，可能有后续数字/小数/指数，回滚等待下一块
                return false;
            }
            else if (_bitStack.CurrentDepth > 0)
            {
                // 容器内数字在 EOF 前缺少 ',' 或闭合括号
                ThrowJsonExceptionAndRestore("Expected depth to be zero at the end of the JSON payload.", in tokenSnapshot);
                return false;
            }

            _tokenStartIndex = tokenStart;
            _valueIsEscaped = false;
            if (numEndTotal == startTotal)
            {
                _hasValueSequence = false;
                _valueSpan = startSpan.Slice(startSegConsumed, numEndSegConsumed - startSegConsumed);
                _valueSequence = ReadOnlySequence<byte>.Empty;
            }
            else
            {
                _hasValueSequence = true;
                _valueSpan = ReadOnlySpan<byte>.Empty;
                _valueSequence = _sequence.Slice(startSeqPos, numEndSeqPos);
            }
            _tokenType = JsonTokenType.Number;
            _previousTokenType = JsonTokenType.Number;
            return true;
        }

        // =========================================================================
        // Skip / TrySkip（失败回滚语义对齐 .NET）
        // =========================================================================

        public void Skip()
        {
            if (!_isFinalBlock)
            {
                throw new InvalidOperationException("Cannot call Skip when IsFinalBlock is false; use TrySkip instead.");
            }
            SkipHelper();
        }

        public bool TrySkip()
        {
            if (_isFinalBlock)
            {
                SkipHelper();
                return true;
            }

            Utf8JsonReader snapshot = this;
            snapshot._bitStack = _bitStack.Clone();
            if (!TrySkipPartial())
            {
                this = snapshot;
                return false;
            }
            return true;
        }

        private void SkipHelper()
        {
            if (_tokenType == JsonTokenType.PropertyName)
            {
                if (!Read())
                    ThrowJsonException("Unexpected end of JSON while skipping property value.");
                while (_tokenType == JsonTokenType.Comment)
                {
                    if (!Read())
                        ThrowJsonException("Unexpected end of JSON while skipping property value.");
                }
            }

            if (_tokenType == JsonTokenType.StartObject || _tokenType == JsonTokenType.StartArray)
            {
                int depth = CurrentDepth;
                do
                {
                    if (!Read())
                        ThrowJsonException("Unexpected end of JSON while skipping container.");
                } while (depth < CurrentDepth || (_tokenType != JsonTokenType.EndObject && _tokenType != JsonTokenType.EndArray));
            }
        }

        private bool TrySkipPartial()
        {
            if (_tokenType == JsonTokenType.PropertyName)
            {
                if (!Read())
                    return false;
                while (_tokenType == JsonTokenType.Comment)
                {
                    if (!Read())
                        return false;
                }
            }

            if (_tokenType == JsonTokenType.StartObject || _tokenType == JsonTokenType.StartArray)
            {
                int depth = CurrentDepth;
                do
                {
                    if (!Read())
                        return false;
                } while (depth < CurrentDepth || (_tokenType != JsonTokenType.EndObject && _tokenType != JsonTokenType.EndArray));
            }

            return true;
        }

        // =========================================================================
        // 内部辅助：为 JsonDocument.ParseValue 提供完整原始字节切片
        // =========================================================================

        internal byte[] CopySliceFrom(long startByteIndex, long endByteIndex)
        {
            int len = (int)(endByteIndex - startByteIndex);
            if (len <= 0) return Array.Empty<byte>();
            if (!_isInputSequence)
            {
                int start = (int)startByteIndex;
                if (start < 0 || start + len > _buffer.Length) return Array.Empty<byte>();
                return _buffer.Slice(start, len).ToArray();
            }
            return _sequence.Slice(startByteIndex, len).ToArray();
        }

        // =========================================================================
        // 字符串 / 注释 / ValueTextEquals / CopyString
        // =========================================================================

        private byte[] GetRawValueBytes()
        {
            if (_hasValueSequence)
                return _valueSequence.ToArray();
            return _valueSpan.ToArray();
        }

        private ReadOnlySpan<byte> GetRawValueSpanOrCopy(out byte[] rented)
        {
            if (!_hasValueSequence)
            {
                rented = null;
                return _valueSpan;
            }
            rented = _valueSequence.ToArray();
            return rented;
        }

        public string GetString()
        {
            if (_tokenType == JsonTokenType.Null) return null;
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string or property name.");

            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            return DecodeJsonUtf8String(raw, _valueIsEscaped);
        }

        public string GetComment()
        {
            if (_tokenType != JsonTokenType.Comment)
                throw new InvalidOperationException("Current token is not a comment.");

            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            ValidateUtf8Strict(raw);
            return Encoding.UTF8.GetString(raw);
        }

        public int CopyString(Span<byte> utf8Destination)
        {
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string or property name.");

            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            if (!_valueIsEscaped)
            {
                ValidateUtf8Strict(raw);
                if (raw.Length > utf8Destination.Length)
                    throw new ArgumentException("Destination buffer is too short.", nameof(utf8Destination));
                raw.CopyTo(utf8Destination);
                return raw.Length;
            }

            string decoded = DecodeJsonUtf8String(raw, isEscaped: true);
            byte[] utf8 = Encoding.UTF8.GetBytes(decoded);
            if (utf8.Length > utf8Destination.Length)
                throw new ArgumentException("Destination buffer is too short.", nameof(utf8Destination));
            utf8.AsSpan().CopyTo(utf8Destination);
            return utf8.Length;
        }

        public int CopyString(Span<char> destination)
        {
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string or property name.");

            string s = GetString();
            if (s.Length > destination.Length)
                throw new ArgumentException("Destination buffer is too short.", nameof(destination));
            s.AsSpan().CopyTo(destination);
            return s.Length;
        }

        public bool ValueTextEquals(string text)
            => ValueTextEquals(text.AsSpan());

        public bool ValueTextEquals(ReadOnlySpan<char> text)
        {
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string or property name.");

            // 检查合法 UTF-16 代理对；非法 UTF-16 永不匹配合法 JSON 字符串
            if (!IsValidUtf16(text))
                return false;

            // 大长度溢出检查（匹配 .NET LookupOverflow 语义：Encoding.UTF8.GetMaxByteCount）
            _ = checked(text.Length * 3);

            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            // 快速长度上界剪枝：未转义 UTF-8 字节数 >= char 数，转义时原始长度同样 >= 解码长度
            if (raw.Length < text.Length)
                return false;

            string decoded = DecodeJsonUtf8String(raw, _valueIsEscaped);
            return decoded.AsSpan().SequenceEqual(text);
        }

        public bool ValueTextEquals(ReadOnlySpan<byte> utf8Text)
        {
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string or property name.");

            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            if (!_valueIsEscaped)
            {
                return raw.SequenceEqual(utf8Text);
            }

            if (utf8Text.Length > raw.Length)
                return false;

            string decoded = DecodeJsonUtf8String(raw, isEscaped: true);
            byte[] decodedUtf8 = Encoding.UTF8.GetBytes(decoded);
            return decodedUtf8.AsSpan().SequenceEqual(utf8Text);
        }

        // =========================================================================
        // Boolean / 数值 / Guid / DateTime / DateTimeOffset / Base64 读取
        // =========================================================================

        public bool GetBoolean()
        {
            if (_tokenType == JsonTokenType.True) return true;
            if (_tokenType == JsonTokenType.False) return false;
            throw new InvalidOperationException("Current token is not a boolean.");
        }

        public byte GetByte() => TryGetByte(out byte v) ? v : throw new FormatException("Invalid byte JSON number.");
        public sbyte GetSByte() => TryGetSByte(out sbyte v) ? v : throw new FormatException("Invalid sbyte JSON number.");
        public short GetInt16() => TryGetInt16(out short v) ? v : throw new FormatException("Invalid Int16 JSON number.");
        public ushort GetUInt16() => TryGetUInt16(out ushort v) ? v : throw new FormatException("Invalid UInt16 JSON number.");
        public int GetInt32() => TryGetInt32(out int v) ? v : throw new FormatException("Invalid Int32 JSON number.");
        public uint GetUInt32() => TryGetUInt32(out uint v) ? v : throw new FormatException("Invalid UInt32 JSON number.");
        public long GetInt64() => TryGetInt64(out long v) ? v : throw new FormatException("Invalid Int64 JSON number.");
        public ulong GetUInt64() => TryGetUInt64(out ulong v) ? v : throw new FormatException("Invalid UInt64 JSON number.");
        public float GetSingle() => TryGetSingle(out float v) ? v : throw new FormatException("Invalid Single JSON number.");
        public double GetDouble() => TryGetDouble(out double v) ? v : throw new FormatException("Invalid Double JSON number.");
        public decimal GetDecimal() => TryGetDecimal(out decimal v) ? v : throw new FormatException("Invalid Decimal JSON number.");
        public Guid GetGuid() => TryGetGuid(out Guid v) ? v : throw new FormatException("Invalid Guid JSON string.");
        public DateTime GetDateTime() => TryGetDateTime(out DateTime v) ? v : throw new FormatException("Invalid DateTime JSON string.");
        public DateTimeOffset GetDateTimeOffset() => TryGetDateTimeOffset(out DateTimeOffset v) ? v : throw new FormatException("Invalid DateTimeOffset JSON string.");
        public byte[] GetBytesFromBase64() => TryGetBytesFromBase64(out byte[] v) ? v : throw new FormatException("Invalid Base64 JSON string.");

        public bool TryGetByte(out byte value)
        {
            EnsureNumber();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            if (!TryParseUnsignedInteger(raw, byte.MaxValue, out ulong u))
            {
                value = default;
                return false;
            }
            value = (byte)u;
            return true;
        }

        public bool TryGetSByte(out sbyte value)
        {
            EnsureNumber();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            if (!TryParseSignedInteger(raw, sbyte.MinValue, sbyte.MaxValue, out long v))
            {
                value = default;
                return false;
            }
            value = (sbyte)v;
            return true;
        }

        public bool TryGetInt16(out short value)
        {
            EnsureNumber();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            if (!TryParseSignedInteger(raw, short.MinValue, short.MaxValue, out long v))
            {
                value = default;
                return false;
            }
            value = (short)v;
            return true;
        }

        public bool TryGetUInt16(out ushort value)
        {
            EnsureNumber();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            if (!TryParseUnsignedInteger(raw, ushort.MaxValue, out ulong u))
            {
                value = default;
                return false;
            }
            value = (ushort)u;
            return true;
        }

        public bool TryGetInt32(out int value)
        {
            EnsureNumber();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            if (!TryParseSignedInteger(raw, int.MinValue, int.MaxValue, out long v))
            {
                value = default;
                return false;
            }
            value = (int)v;
            return true;
        }

        public bool TryGetUInt32(out uint value)
        {
            EnsureNumber();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            if (!TryParseUnsignedInteger(raw, uint.MaxValue, out ulong u))
            {
                value = default;
                return false;
            }
            value = (uint)u;
            return true;
        }

        public bool TryGetInt64(out long value)
        {
            EnsureNumber();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            return TryParseSignedInteger(raw, long.MinValue, long.MaxValue, out value);
        }

        public bool TryGetUInt64(out ulong value)
        {
            EnsureNumber();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            return TryParseUnsignedInteger(raw, ulong.MaxValue, out value);
        }

        public bool TryGetSingle(out float value)
        {
            EnsureNumber();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            if (float.TryParse(Encoding.UTF8.GetString(raw), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && !float.IsNaN(value))
            {
                return true;
            }
            value = default;
            return false;
        }

        public bool TryGetDouble(out double value)
        {
            EnsureNumber();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            if (double.TryParse(Encoding.UTF8.GetString(raw), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && !double.IsNaN(value))
            {
                return true;
            }
            value = default;
            return false;
        }

        public bool TryGetDecimal(out decimal value)
        {
            EnsureNumber();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            if (decimal.TryParse(Encoding.UTF8.GetString(raw), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }
            value = default;
            return false;
        }

        public bool TryGetGuid(out Guid value)
        {
            EnsureString();
            string s;
            try { s = GetString(); }
            catch { value = default; return false; }

            // .NET Utf8JsonReader.TryGetGuid 仅接受标准 "D" 格式（36 字符 xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx）
            if (s == null || s.Length != 36 || s[8] != '-' || s[13] != '-' || s[18] != '-' || s[23] != '-')
            {
                value = default;
                return false;
            }
            return Guid.TryParse(s, out value);
        }

        public bool TryGetDateTime(out DateTime value)
        {
            EnsureString();
            string s;
            try { s = GetString(); }
            catch { value = default; return false; }

            return JsonIsoDateParser.TryParseDateTime(s, out value);
        }

        public bool TryGetDateTimeOffset(out DateTimeOffset value)
        {
            EnsureString();
            string s;
            try { s = GetString(); }
            catch { value = default; return false; }

            return JsonIsoDateParser.TryParseDateTimeOffset(s, out value);
        }

        public bool TryGetBytesFromBase64(out byte[] value)
        {
            EnsureString();
            ReadOnlySpan<byte> raw = GetRawValueSpanOrCopy(out _);
            string s;
            if (!_valueIsEscaped)
            {
                // 未转义字符串：直接验证纯 ASCII Base64 字节，非法 UTF-8 字节返回 false（不抛 InvalidOperationException）
                char[] chars = new char[raw.Length];
                for (int i = 0; i < raw.Length; i++)
                {
                    byte b = raw[i];
                    if (b >= 0x80 || b == (byte)' ' || b == (byte)'\t' || b == (byte)'\r' || b == (byte)'\n')
                    {
                        value = null;
                        return false;
                    }
                    chars[i] = (char)b;
                }
                s = new string(chars);
            }
            else
            {
                // 转义字符串：孤立 UTF-16 代理对必须传播 InvalidOperationException（对齐 .NET 行为）
                s = GetString();
                if (s == null)
                {
                    value = null;
                    return false;
                }
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    {
                        value = null;
                        return false;
                    }
                }
            }
            try
            {
                value = Convert.FromBase64String(s);
                return true;
            }
            catch
            {
                value = null;
                return false;
            }
        }

        private void EnsureNumber()
        {
            if (_tokenType != JsonTokenType.Number)
                throw new InvalidOperationException("Current token is not a number.");
        }

        private void EnsureString()
        {
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string or property name.");
        }

        // =========================================================================
        // 严格整数 / UTF-8 / UTF-16 / JSON 字符串解码辅助
        // =========================================================================

        private static bool TryParseUnsignedInteger(ReadOnlySpan<byte> raw, ulong max, out ulong result)
        {
            result = 0;
            if (raw.Length == 0) return false;
            ulong acc = 0;
            // JSON 整数不允许带符号、小数点或科学计数法
            for (int i = 0; i < raw.Length; i++)
            {
                byte b = raw[i];
                if (b < (byte)'0' || b > (byte)'9') { result = 0; return false; }
                ulong digit = (ulong)(b - (byte)'0');
                if (acc > (max - digit) / 10UL) { result = 0; return false; }
                acc = acc * 10UL + digit;
            }
            result = acc;
            return true;
        }

        private static bool TryParseSignedInteger(ReadOnlySpan<byte> raw, long min, long max, out long result)
        {
            result = 0;
            if (raw.Length == 0) return false;
            int i = 0;
            bool neg = false;
            if (raw[0] == (byte)'-')
            {
                neg = true;
                i = 1;
                if (i >= raw.Length) return false;
            }

            ulong limit = neg ? (ulong)(-(min + 1)) + 1UL : (ulong)max;
            ulong acc = 0;
            for (; i < raw.Length; i++)
            {
                byte b = raw[i];
                if (b < (byte)'0' || b > (byte)'9') { result = 0; return false; }
                ulong digit = (ulong)(b - (byte)'0');
                if (acc > (limit - digit) / 10UL) { result = 0; return false; }
                acc = acc * 10UL + digit;
            }

            if (neg)
            {
                if (acc == 0) { result = 0; return true; }
                if (acc == (ulong)long.MaxValue + 1UL)
                {
                    if (min == long.MinValue) { result = long.MinValue; return true; }
                    result = 0;
                    return false;
                }
                long signedVal = -(long)acc;
                if (signedVal < min) { result = 0; return false; }
                result = signedVal;
                return true;
            }
            if ((long)acc > max) { result = 0; return false; }
            result = (long)acc;
            return true;
        }

        private static bool IsHexDigit(byte b)
            => (b >= (byte)'0' && b <= (byte)'9')
            || (b >= (byte)'a' && b <= (byte)'f')
            || (b >= (byte)'A' && b <= (byte)'F');

        private static int HexVal(byte b)
        {
            if (b >= (byte)'0' && b <= (byte)'9') return b - (byte)'0';
            if (b >= (byte)'a' && b <= (byte)'f') return 10 + (b - (byte)'a');
            return 10 + (b - (byte)'A');
        }

        private static bool IsValidUtf16(ReadOnlySpan<char> text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 >= text.Length || !char.IsLowSurrogate(text[i + 1]))
                        return false;
                    i++;
                }
                else if (char.IsLowSurrogate(c))
                {
                    return false;
                }
            }
            return true;
        }

        internal static void ValidateUtf8Strict(ReadOnlySpan<byte> bytes)
        {
            const string msg = "Cannot transcode invalid UTF-8 JSON text to UTF-16 string.";
            int i = 0;
            int n = bytes.Length;
            while (i < n)
            {
                byte b0 = bytes[i];
                if (b0 < 0x80)
                {
                    i++;
                }
                else if (b0 >= 0xC2 && b0 <= 0xDF)
                {
                    if (i + 1 >= n || (bytes[i + 1] & 0xC0) != 0x80)
                        throw new InvalidOperationException(msg);
                    i += 2;
                }
                else if (b0 >= 0xE0 && b0 <= 0xEF)
                {
                    if (i + 2 >= n)
                        throw new InvalidOperationException(msg);
                    byte b1 = bytes[i + 1], b2 = bytes[i + 2];
                    if ((b1 & 0xC0) != 0x80 || (b2 & 0xC0) != 0x80)
                        throw new InvalidOperationException(msg);
                    if (b0 == 0xE0 && b1 < 0xA0)
                        throw new InvalidOperationException(msg);
                    if (b0 == 0xED && b1 >= 0xA0)
                        throw new InvalidOperationException(msg);
                    i += 3;
                }
                else if (b0 >= 0xF0 && b0 <= 0xF4)
                {
                    if (i + 3 >= n)
                        throw new InvalidOperationException(msg);
                    byte b1 = bytes[i + 1], b2 = bytes[i + 2], b3 = bytes[i + 3];
                    if ((b1 & 0xC0) != 0x80 || (b2 & 0xC0) != 0x80 || (b3 & 0xC0) != 0x80)
                        throw new InvalidOperationException(msg);
                    if (b0 == 0xF0 && b1 < 0x90)
                        throw new InvalidOperationException(msg);
                    if (b0 == 0xF4 && b1 >= 0x90)
                        throw new InvalidOperationException(msg);
                    i += 4;
                }
                else
                {
                    throw new InvalidOperationException(msg);
                }
            }
        }

        private static string DecodeJsonUtf8String(ReadOnlySpan<byte> raw, bool isEscaped)
        {
            ValidateUtf8Strict(raw);
            if (!isEscaped)
                return Encoding.UTF8.GetString(raw);

            var sb = new StringBuilder(raw.Length);
            int i = 0;
            int n = raw.Length;
            while (i < n)
            {
                byte b = raw[i];
                if (b != (byte)'\\')
                {
                    int start = i;
                    while (i < n && raw[i] != (byte)'\\') i++;
                    sb.Append(Encoding.UTF8.GetString(raw.Slice(start, i - start)));
                    continue;
                }

                i++; // '\'
                if (i >= n) throw new InvalidOperationException("Invalid JSON escape sequence.");
                byte esc = raw[i++];
                switch (esc)
                {
                    case (byte)'"': sb.Append('"'); break;
                    case (byte)'\\': sb.Append('\\'); break;
                    case (byte)'/': sb.Append('/'); break;
                    case (byte)'b': sb.Append('\b'); break;
                    case (byte)'f': sb.Append('\f'); break;
                    case (byte)'n': sb.Append('\n'); break;
                    case (byte)'r': sb.Append('\r'); break;
                    case (byte)'t': sb.Append('\t'); break;
                    case (byte)'u':
                        if (i + 4 > n) throw new InvalidOperationException("Invalid \\u escape sequence.");
                        int code = (HexVal(raw[i]) << 12) | (HexVal(raw[i + 1]) << 8) | (HexVal(raw[i + 2]) << 4) | HexVal(raw[i + 3]);
                        i += 4;
                        char ch = (char)code;
                        if (char.IsHighSurrogate(ch))
                        {
                            if (i + 6 <= n && raw[i] == (byte)'\\' && raw[i + 1] == (byte)'u')
                            {
                                int lowCode = (HexVal(raw[i + 2]) << 12) | (HexVal(raw[i + 3]) << 8) | (HexVal(raw[i + 4]) << 4) | HexVal(raw[i + 5]);
                                char lowCh = (char)lowCode;
                                if (!char.IsLowSurrogate(lowCh))
                                    throw new InvalidOperationException("Unpaired high surrogate in JSON string.");
                                i += 6;
                                sb.Append(ch);
                                sb.Append(lowCh);
                            }
                            else
                            {
                                throw new InvalidOperationException("Unpaired high surrogate in JSON string.");
                            }
                        }
                        else if (char.IsLowSurrogate(ch))
                        {
                            throw new InvalidOperationException("Unpaired low surrogate in JSON string.");
                        }
                        else
                        {
                            sb.Append(ch);
                        }
                        break;
                    default:
                        throw new InvalidOperationException("Unknown JSON escape character.");
                }
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// 严格 ISO-8601-1:2019（扩展格式）DateTime / DateTimeOffset 解析器（对齐 System.Text.Json 规范，含 24:00:00 午夜进位）。
    /// </summary>
    internal static class JsonIsoDateParser
    {
        public static bool TryParseDateTime(string s, out DateTime value)
        {
            value = default;
            if (!TryParseCore(s, out DateTime baseDt, out bool hasOffset, out bool isUtc, out TimeSpan offset))
                return false;

            if (isUtc)
            {
                value = DateTime.SpecifyKind(baseDt, DateTimeKind.Utc);
                return true;
            }
            if (hasOffset)
            {
                long utcTicks = baseDt.Ticks - offset.Ticks;
                if (utcTicks < DateTime.MinValue.Ticks || utcTicks > DateTime.MaxValue.Ticks)
                    return false;
                DateTime utc = new DateTime(utcTicks, DateTimeKind.Utc);
                value = utc.ToLocalTime();
                return true;
            }
            value = DateTime.SpecifyKind(baseDt, DateTimeKind.Unspecified);
            return true;
        }

        public static bool TryParseDateTimeOffset(string s, out DateTimeOffset value)
        {
            value = default;
            if (!TryParseCore(s, out DateTime baseDt, out bool hasOffset, out bool isUtc, out TimeSpan offset))
                return false;

            if (isUtc)
            {
                value = new DateTimeOffset(baseDt.Ticks, TimeSpan.Zero);
                return true;
            }
            if (hasOffset)
            {
                long utcTicks = baseDt.Ticks - offset.Ticks;
                if (utcTicks < DateTime.MinValue.Ticks || utcTicks > DateTime.MaxValue.Ticks)
                    return false;
                value = new DateTimeOffset(baseDt.Ticks, offset);
                return true;
            }

            TimeSpan localOffset = TimeZoneInfo.Local.GetUtcOffset(baseDt);
            long localUtcTicks = baseDt.Ticks - localOffset.Ticks;
            if (localUtcTicks < DateTime.MinValue.Ticks || localUtcTicks > DateTime.MaxValue.Ticks)
                return false;
            value = new DateTimeOffset(baseDt.Ticks, localOffset);
            return true;
        }

        private static bool TryParseCore(string s, out DateTime baseDt, out bool hasOffset, out bool isUtc, out TimeSpan offset)
        {
            baseDt = default;
            hasOffset = false;
            isUtc = false;
            offset = TimeSpan.Zero;

            if (string.IsNullOrEmpty(s) || s.Length < 10)
                return false;

            // YYYY-MM-DD
            if (!TryReadDigits(s, 0, 4, out int year) || s[4] != '-' ||
                !TryReadDigits(s, 5, 2, out int month) || s[7] != '-' ||
                !TryReadDigits(s, 8, 2, out int day))
                return false;

            if (year < 1 || year > 9999 || month < 1 || month > 12)
                return false;
            if (day < 1 || day > DateTime.DaysInMonth(year, month))
                return false;

            if (s.Length == 10)
            {
                baseDt = new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Unspecified);
                return true;
            }

            // 必须紧跟 'T'（ISO-8601 扩展格式要求大写 'T'）
            if (s[10] != 'T' || s.Length < 19)
                return false;

            // HH:MM:SS
            if (!TryReadDigits(s, 11, 2, out int hour) || s[13] != ':' ||
                !TryReadDigits(s, 14, 2, out int minute) || s[16] != ':' ||
                !TryReadDigits(s, 17, 2, out int second))
                return false;

            bool isHour24 = (hour == 24);
            if (isHour24)
            {
                if (minute != 0 || second != 0)
                    return false;
            }
            else if (hour < 0 || hour > 23 || minute < 0 || minute > 59 || second < 0 || second > 59)
            {
                return false;
            }

            int pos = 19;
            long fracTicks = 0;

            // 可选小数秒：'.' 后跟 1..16 位数字（前 7 位计入 ticks，其余必须全为 ASCII 数字）
            if (pos < s.Length && s[pos] == '.')
            {
                pos++;
                int fracStart = pos;
                int scale = 1000000;
                while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9')
                {
                    int digit = s[pos] - '0';
                    if (isHour24 && digit != 0)
                        return false;
                    if (scale > 0)
                    {
                        fracTicks += (long)digit * scale;
                        scale /= 10;
                    }
                    pos++;
                }
                int fracLen = pos - fracStart;
                if (fracLen == 0 || fracLen > 16)
                    return false;
            }

            // 可选时区偏移：'Z' 或 ('+'/'-')HH:MM
            if (pos < s.Length)
            {
                char tz = s[pos];
                if (tz == 'Z')
                {
                    pos++;
                    if (pos != s.Length) return false;
                    isUtc = true;
                }
                else if (tz == '+' || tz == '-')
                {
                    if (pos + 6 != s.Length || s[pos + 3] != ':')
                        return false;
                    if (!TryReadDigits(s, pos + 1, 2, out int offH) ||
                        !TryReadDigits(s, pos + 4, 2, out int offM))
                        return false;
                    if (offH > 14 || offM > 59 || (offH == 14 && offM > 0))
                        return false;
                    hasOffset = true;
                    offset = new TimeSpan(offH, offM, 0);
                    if (tz == '-') offset = -offset;
                    pos += 6;
                }
                else
                {
                    return false;
                }
            }

            if (pos != s.Length)
                return false;

            if (isHour24)
            {
                DateTime dayStart = new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Unspecified);
                if (dayStart.Ticks > DateTime.MaxValue.Ticks - TimeSpan.TicksPerDay)
                    return false;
                baseDt = new DateTime(dayStart.Ticks + TimeSpan.TicksPerDay, DateTimeKind.Unspecified);
            }
            else
            {
                DateTime dt = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Unspecified);
                baseDt = new DateTime(dt.Ticks + fracTicks, DateTimeKind.Unspecified);
            }

            return true;
        }

        private static bool TryReadDigits(string s, int start, int count, out int value)
        {
            value = 0;
            if (start + count > s.Length) return false;
            for (int i = 0; i < count; i++)
            {
                char c = s[start + i];
                if (c < '0' || c > '9') return false;
                value = value * 10 + (c - '0');
            }
            return true;
        }
    }
}
