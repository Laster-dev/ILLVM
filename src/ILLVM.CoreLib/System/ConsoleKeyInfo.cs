namespace System
{
    /// <summary>描述按下的控制台键，包括控制台键表示的字符以及 Shift、Alt 和 Ctrl 修饰键的状态。</summary>
    public readonly struct ConsoleKeyInfo
    {
        private readonly char _keyChar;
        private readonly ConsoleKey _key;
        private readonly ConsoleModifiers _mods;

        /// <summary>使用指定的字符、控制台键和修饰键初始化 ConsoleKeyInfo 结构的新实例。</summary>
        public ConsoleKeyInfo(char keyChar, ConsoleKey key, bool shift, bool alt, bool control)
        {
            if (((int)key) < 0 || ((int)key) > 255)
                throw new ArgumentOutOfRangeException("key");

            _keyChar = keyChar;
            _key = key;
            _mods = ConsoleModifiers.None;
            if (shift) _mods |= ConsoleModifiers.Shift;
            if (alt) _mods |= ConsoleModifiers.Alt;
            if (control) _mods |= ConsoleModifiers.Control;
        }

        /// <summary>获取由当前 ConsoleKeyInfo 对象表示的 Unicode 字符。</summary>
        public char KeyChar => _keyChar;

        /// <summary>获取由当前 ConsoleKeyInfo 对象表示的控制台键。</summary>
        public ConsoleKey Key => _key;

        /// <summary>获取与控制台键同时按下的一个或多个修饰键的按位组合。</summary>
        public ConsoleModifiers Modifiers => _mods;

        /// <summary>返回一个值，该值指示指定的 ConsoleKeyInfo 对象是否等于当前对象。</summary>
        public bool Equals(ConsoleKeyInfo obj)
            => _keyChar == obj._keyChar && _key == obj._key && _mods == obj._mods;

        /// <summary>返回当前 ConsoleKeyInfo 对象的哈希代码。</summary>
        public override int GetHashCode()
            => (int)_keyChar | ((int)_key << 16) | ((int)_mods << 24);

        public static bool operator ==(ConsoleKeyInfo a, ConsoleKeyInfo b) => a.Equals(b);
        public static bool operator !=(ConsoleKeyInfo a, ConsoleKeyInfo b) => !a.Equals(b);
    }
}
