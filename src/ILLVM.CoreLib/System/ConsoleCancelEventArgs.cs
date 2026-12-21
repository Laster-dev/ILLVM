namespace System
{
    /// <summary>为 Console.CancelKeyPress 事件提供数据。</summary>
    public sealed class ConsoleCancelEventArgs
    {
        private readonly ConsoleSpecialKey _specialKey;
        private bool _cancel;

        internal ConsoleCancelEventArgs(ConsoleSpecialKey specialKey)
        {
            _specialKey = specialKey;
            _cancel = false;
        }

        /// <summary>获取或设置一个值，该值指示同时按下 Ctrl 与 C/Break 是否应终止当前进程（true 表示取消终止）。</summary>
        public bool Cancel
        {
            get => _cancel;
            set => _cancel = value;
        }

        /// <summary>获取中断当前进程的修饰键和控制台键的组合。</summary>
        public ConsoleSpecialKey SpecialKey => _specialKey;
    }
}
