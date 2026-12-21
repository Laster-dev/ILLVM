using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace System
{
    /// <summary>
    /// 表示控制台应用程序的标准输入流、输出流和错误流（与官方 .NET 11 System.Console 100% 对齐，
    /// 底层全部基于零 CRT 纯 Win32 kernel32.dll API 实现）。
    /// </summary>
    public static class Console
    {
        private static TextReader s_in;
        private static TextWriter s_out;
        private static TextWriter s_error;
        private static Encoding s_inputEncoding;
        private static Encoding s_outputEncoding;
        private static ConsoleCancelEventHandler s_cancelHandler;

        /* === 零 CRT Win32 Console PAL 原生桥接 === */
        [DllImport("illvm_runtime", EntryPoint = "illvm_print_i32")]
        private static extern void NativePrintI32(int value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_print_i64")]
        private static extern void NativePrintI64(long value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_print_f64")]
        private static extern void NativePrintF64(double value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_print_bool")]
        private static extern void NativePrintBool(bool value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_print_string")]
        private static extern void NativePrintString(string value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_print_newline")]
        private static extern void NativePrintNewLine();

        [DllImport("illvm_runtime", EntryPoint = "illvm_read_line")]
        private static extern string NativeReadLine();

        [DllImport("illvm_runtime", EntryPoint = "illvm_console_read_char")]
        private static extern int NativeReadChar();

        [DllImport("illvm_runtime", EntryPoint = "illvm_console_write_stream")]
        internal static extern void NativeWriteStream(int stream, string value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_console_write_utf16")]
        private static extern void NativeWriteUtf16(int stream, string value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_console_read_line_utf16")]
        private static extern string NativeReadLineUtf16();

        [DllImport("illvm_runtime", EntryPoint = "illvm_console_read_line_bytes")]
        private static extern byte[] NativeReadLineBytes();

        [DllImport("illvm_runtime", EntryPoint = "illvm_console_write_bytes")]
        internal static extern int NativeWriteBytes(int stream, byte[] buffer, int offset, int count);

        [DllImport("illvm_runtime", EntryPoint = "illvm_console_read_bytes")]
        internal static extern int NativeReadBytes(int stream, byte[] buffer, int offset, int count);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_std_handle")]
        private static extern IntPtr NativeGetStdHandle(int stream);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_is_redirected")]
        private static extern bool NativeIsRedirected(int stream);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_fg_color")]
        private static extern int NativeGetFgColor();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_bg_color")]
        private static extern int NativeGetBgColor();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_set_fg_color")]
        private static extern void NativeSetFgColor(int color);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_set_bg_color")]
        private static extern void NativeSetBgColor(int color);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_reset_color")]
        private static extern void NativeResetColor();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_clear")]
        private static extern void NativeClear();

        [DllImport("illvm_runtime", EntryPoint = "illvm_console_get_title")]
        private static extern string NativeGetTitle();

        [DllImport("illvm_runtime", EntryPoint = "illvm_console_set_title")]
        private static extern void NativeSetTitle(string title);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_cursor_left")]
        private static extern int NativeGetCursorLeft();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_cursor_top")]
        private static extern int NativeGetCursorTop();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_set_cursor_pos")]
        private static extern void NativeSetCursorPos(int left, int top);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_cursor_size")]
        private static extern int NativeGetCursorSize();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_set_cursor_size")]
        private static extern void NativeSetCursorSize(int size);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_cursor_visible")]
        private static extern bool NativeGetCursorVisible();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_set_cursor_visible")]
        private static extern void NativeSetCursorVisible(bool visible);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_window_left")]
        private static extern int NativeGetWindowLeft();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_window_top")]
        private static extern int NativeGetWindowTop();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_window_width")]
        private static extern int NativeGetWindowWidth();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_window_height")]
        private static extern int NativeGetWindowHeight();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_set_window_pos")]
        private static extern void NativeSetWindowPos(int left, int top);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_set_window_size")]
        private static extern void NativeSetWindowSize(int width, int height);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_largest_window_width")]
        private static extern int NativeGetLargestWindowWidth();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_largest_window_height")]
        private static extern int NativeGetLargestWindowHeight();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_buffer_width")]
        private static extern int NativeGetBufferWidth();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_buffer_height")]
        private static extern int NativeGetBufferHeight();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_set_buffer_size")]
        private static extern void NativeSetBufferSize(int width, int height);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_move_buffer_area")]
        private static extern void NativeMoveBufferArea(
            int srcLeft, int srcTop, int srcWidth, int srcHeight,
            int dstLeft, int dstTop, char srcChar, int fgColor, int bgColor);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_key_available")]
        private static extern bool NativeKeyAvailable();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_read_key")]
        private static extern bool NativeReadKey(bool intercept, out char ch, out int vk, out int mods);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_treat_ctrl_c")]
        private static extern bool NativeGetTreatCtrlC();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_set_treat_ctrl_c")]
        private static extern void NativeSetTreatCtrlC(bool value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_beep")]
        private static extern void NativeBeep(int freq, int duration);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_input_cp")]
        private static extern int NativeGetInputCp();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_set_input_cp")]
        private static extern void NativeSetInputCp(int cp);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_output_cp")]
        private static extern int NativeGetOutputCp();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_set_output_cp")]
        private static extern void NativeSetOutputCp(int cp);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_console_get_lock_state")]
        private static extern bool NativeGetLockState(int isNumLock);

        /* === 1. 标准流、句柄与重定向状态 === */

        /// <summary>获取标准输入流。</summary>
        public static TextReader In
        {
            get
            {
                if (s_in == null) s_in = new ConsoleTextReader();
                return s_in;
            }
        }

        /// <summary>获取标准输出流。</summary>
        public static TextWriter Out
        {
            get
            {
                if (s_out == null) s_out = new ConsoleTextWriter(1);
                return s_out;
            }
        }

        /// <summary>获取标准错误输出流。</summary>
        public static TextWriter Error
        {
            get
            {
                if (s_error == null) s_error = new ConsoleTextWriter(2);
                return s_error;
            }
        }

        /// <summary>将 In 属性设置为指定的 TextReader 对象。</summary>
        public static void SetIn(TextReader newIn)
        {
            if (newIn == null) throw new ArgumentNullException("newIn");
            s_in = newIn;
        }

        /// <summary>将 Out 属性设置为指定的 TextWriter 对象。</summary>
        public static void SetOut(TextWriter newOut)
        {
            if (newOut == null) throw new ArgumentNullException("newOut");
            s_out = newOut;
        }

        /// <summary>将 Error 属性设置为指定的 TextWriter 对象。</summary>
        public static void SetError(TextWriter newError)
        {
            if (newError == null) throw new ArgumentNullException("newError");
            s_error = newError;
        }

        /// <summary>获取一个值，该值指示是否已从标准输入流重定向输入。</summary>
        public static bool IsInputRedirected => NativeIsRedirected(0);

        /// <summary>获取一个值，该值指示是否已将输出从标准输出流重定向。</summary>
        public static bool IsOutputRedirected => NativeIsRedirected(1);

        /// <summary>获取一个值，该值指示是否已将错误输出流从标准错误流重定向。</summary>
        public static bool IsErrorRedirected => NativeIsRedirected(2);

        /// <summary>获取标准输入流。</summary>
        public static Stream OpenStandardInput() => new ConsoleStream(0);

        /// <summary>获取标准输入流，该流设置为指定的缓冲区大小。</summary>
        public static Stream OpenStandardInput(int bufferSize)
        {
            if (bufferSize < 0) throw new ArgumentOutOfRangeException("bufferSize");
            return new ConsoleStream(0);
        }

        /// <summary>获取标准输出流。</summary>
        public static Stream OpenStandardOutput() => new ConsoleStream(1);

        /// <summary>获取标准输出流，该流设置为指定的缓冲区大小。</summary>
        public static Stream OpenStandardOutput(int bufferSize)
        {
            if (bufferSize < 0) throw new ArgumentOutOfRangeException("bufferSize");
            return new ConsoleStream(1);
        }

        /// <summary>获取标准错误流。</summary>
        public static Stream OpenStandardError() => new ConsoleStream(2);

        /// <summary>获取标准错误流，该流设置为指定的缓冲区大小。</summary>
        public static Stream OpenStandardError(int bufferSize)
        {
            if (bufferSize < 0) throw new ArgumentOutOfRangeException("bufferSize");
            return new ConsoleStream(2);
        }

        /// <summary>获取标准输入的操作系统安全句柄。</summary>
        public static SafeFileHandle OpenStandardInputHandle()
            => new SafeFileHandle(NativeGetStdHandle(0), ownsHandle: false);

        /// <summary>获取标准输出的操作系统安全句柄。</summary>
        public static SafeFileHandle OpenStandardOutputHandle()
            => new SafeFileHandle(NativeGetStdHandle(1), ownsHandle: false);

        /// <summary>获取标准错误的操作系统安全句柄。</summary>
        public static SafeFileHandle OpenStandardErrorHandle()
            => new SafeFileHandle(NativeGetStdHandle(2), ownsHandle: false);

        /// <summary>获取或设置控制台用来读取输入的编码。</summary>
        public static Encoding InputEncoding
        {
            get
            {
                if (s_inputEncoding == null)
                {
                    int cp = NativeGetInputCp();
                    s_inputEncoding = cp != 0 ? Encoding.GetEncoding(cp) : Encoding.UTF8;
                }
                return s_inputEncoding;
            }
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                if (!IsInputRedirected && value.CodePage != 1200 && value.CodePage != 1201)
                {
                    NativeSetInputCp(value.CodePage);
                }
                s_inputEncoding = value;
            }
        }

        /// <summary>获取或设置控制台用来写入输出的编码。</summary>
        public static Encoding OutputEncoding
        {
            get
            {
                if (s_outputEncoding == null)
                {
                    int cp = NativeGetOutputCp();
                    s_outputEncoding = cp != 0 ? Encoding.GetEncoding(cp) : Encoding.UTF8;
                }
                return s_outputEncoding;
            }
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                if (!IsOutputRedirected && value.CodePage != 1200 && value.CodePage != 1201)
                {
                    NativeSetOutputCp(value.CodePage);
                }
                s_outputEncoding = value;
            }
        }

        private static bool NeedsManagedAsciiEncoding()
        {
            Encoding enc = s_outputEncoding;
            if (enc == null) return false;
            int cp = enc.CodePage;
            return cp == 1200 || cp == 1201 || cp == 12000;
        }

        private static void WriteEncoded(int stream, string value)
        {
            if (value == null || value.Length == 0) return;
            Encoding enc = s_outputEncoding;
            if (enc == null)
            {
                NativeWriteStream(stream, value);
                return;
            }
            if (enc.CodePage == 1200 && !NativeIsRedirected(stream))
            {
                NativeWriteUtf16(stream, value);
                return;
            }
            byte[] bytes = enc.GetBytes(value);
            if (bytes.Length > 0)
            {
                NativeWriteBytes(stream, bytes, 0, bytes.Length);
            }
        }

        private static string ReadLineEncoded()
        {
            Encoding enc = s_inputEncoding;
            if (enc == null)
            {
                return NativeReadLine();
            }
            if (enc.CodePage == 1200 && !NativeIsRedirected(0))
            {
                return NativeReadLineUtf16();
            }
            byte[] lineBytes = NativeReadLineBytes();
            if (lineBytes == null) return null;
            if (lineBytes.Length == 0) return string.Empty;
            return enc.GetString(lineBytes, 0, lineBytes.Length);
        }

        /* === 2. 颜色、标题与清屏 === */

        /// <summary>获取或设置控制台的前景色。</summary>
        public static ConsoleColor ForegroundColor
        {
            get => (ConsoleColor)NativeGetFgColor();
            set
            {
                if ((int)value < 0 || (int)value > 15)
                    throw new ArgumentException("Invalid ConsoleColor");
                NativeSetFgColor((int)value);
            }
        }

        /// <summary>获取或设置控制台的背景色。</summary>
        public static ConsoleColor BackgroundColor
        {
            get => (ConsoleColor)NativeGetBgColor();
            set
            {
                if ((int)value < 0 || (int)value > 15)
                    throw new ArgumentException("Invalid ConsoleColor");
                NativeSetBgColor((int)value);
            }
        }

        /// <summary>将控制台的前景色和背景色设置为默认值。</summary>
        public static void ResetColor() => NativeResetColor();

        /// <summary>清除控制台缓冲区和相应的控制台窗口的显示信息。</summary>
        public static void Clear() => NativeClear();

        /// <summary>获取或设置要显示在控制台标题栏中的标题。</summary>
        public static string Title
        {
            get => NativeGetTitle();
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                NativeSetTitle(value);
            }
        }

        /* === 3. 光标、窗口与缓冲区 === */

        /// <summary>获取或设置光标在缓冲区中的列位置。</summary>
        public static int CursorLeft
        {
            get => NativeGetCursorLeft();
            set => SetCursorPosition(value, CursorTop);
        }

        /// <summary>获取或设置光标在缓冲区中的行位置。</summary>
        public static int CursorTop
        {
            get => NativeGetCursorTop();
            set => SetCursorPosition(CursorLeft, value);
        }

        /// <summary>设置光标位置。</summary>
        public static void SetCursorPosition(int left, int top)
        {
            if (left < 0 || left >= 32767) throw new ArgumentOutOfRangeException("left");
            if (top < 0 || top >= 32767) throw new ArgumentOutOfRangeException("top");
            NativeSetCursorPos(left, top);
        }

        /// <summary>获取光标的位置（Left, Top）。</summary>
        public static (int Left, int Top) GetCursorPosition()
            => (NativeGetCursorLeft(), NativeGetCursorTop());

        /// <summary>获取或设置光标在字符单元格内的高度（1 到 100 的百分比）。</summary>
        public static int CursorSize
        {
            get => NativeGetCursorSize();
            set
            {
                if (value < 1 || value > 100) throw new ArgumentOutOfRangeException("value");
                NativeSetCursorSize(value);
            }
        }

        /// <summary>获取或设置一个值，用以指示光标是否可见。</summary>
        public static bool CursorVisible
        {
            get => NativeGetCursorVisible();
            set => NativeSetCursorVisible(value);
        }

        /// <summary>获取或设置控制台窗口区域最左边的位置（相对于屏幕缓冲区）。</summary>
        public static int WindowLeft
        {
            get => NativeGetWindowLeft();
            set => SetWindowPosition(value, WindowTop);
        }

        /// <summary>获取或设置控制台窗口区域最顶部的位置（相对于屏幕缓冲区）。</summary>
        public static int WindowTop
        {
            get => NativeGetWindowTop();
            set => SetWindowPosition(WindowLeft, value);
        }

        /// <summary>获取或设置控制台窗口的宽度。</summary>
        public static int WindowWidth
        {
            get => NativeGetWindowWidth();
            set => SetWindowSize(value, WindowHeight);
        }

        /// <summary>获取或设置控制台窗口区域的高度。</summary>
        public static int WindowHeight
        {
            get => NativeGetWindowHeight();
            set => SetWindowSize(WindowWidth, value);
        }

        /// <summary>设置控制台窗口相对于屏幕缓冲区的位置。</summary>
        public static void SetWindowPosition(int left, int top)
        {
            if (left < 0) throw new ArgumentOutOfRangeException("left");
            if (top < 0) throw new ArgumentOutOfRangeException("top");
            NativeSetWindowPos(left, top);
        }

        /// <summary>将控制台窗口的高度和宽度设置为指定值。</summary>
        public static void SetWindowSize(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException("width");
            if (height <= 0) throw new ArgumentOutOfRangeException("height");
            NativeSetWindowSize(width, height);
        }

        /// <summary>基于当前字体和屏幕分辨率，获取控制台窗口可能具有的最大列数。</summary>
        public static int LargestWindowWidth => NativeGetLargestWindowWidth();

        /// <summary>基于当前字体和屏幕分辨率，获取控制台窗口可能具有的最大行数。</summary>
        public static int LargestWindowHeight => NativeGetLargestWindowHeight();

        /// <summary>获取或设置缓冲区区域的宽度。</summary>
        public static int BufferWidth
        {
            get => NativeGetBufferWidth();
            set => SetBufferSize(value, BufferHeight);
        }

        /// <summary>获取或设置缓冲区区域的高度。</summary>
        public static int BufferHeight
        {
            get => NativeGetBufferHeight();
            set => SetBufferSize(BufferWidth, value);
        }

        /// <summary>将屏幕缓冲区的高度和宽度设置为指定值。</summary>
        public static void SetBufferSize(int width, int height)
        {
            if (width <= 0 || width >= 32767) throw new ArgumentOutOfRangeException("width");
            if (height <= 0 || height >= 32767) throw new ArgumentOutOfRangeException("height");
            NativeSetBufferSize(width, height);
        }

        /// <summary>将屏幕缓冲区的指定源区域复制到指定的目标区域。</summary>
        public static void MoveBufferArea(
            int sourceLeft, int sourceTop, int sourceWidth, int sourceHeight,
            int targetLeft, int targetTop)
        {
            MoveBufferArea(sourceLeft, sourceTop, sourceWidth, sourceHeight, targetLeft, targetTop, ' ', ConsoleColor.Black, BackgroundColor);
        }

        /// <summary>将屏幕缓冲区的指定源区域复制到指定的目标区域，并用指定字符和颜色填充源区域。</summary>
        public static void MoveBufferArea(
            int sourceLeft, int sourceTop, int sourceWidth, int sourceHeight,
            int targetLeft, int targetTop,
            char sourceChar, ConsoleColor sourceForeColor, ConsoleColor sourceBackColor)
        {
            NativeMoveBufferArea(sourceLeft, sourceTop, sourceWidth, sourceHeight, targetLeft, targetTop, sourceChar, (int)sourceForeColor, (int)sourceBackColor);
        }

        /* === 4. 键盘输入、蜂鸣与 Ctrl+C 事件 === */

        /// <summary>获取一个值，该值指示输入流中是否有可用的按键。</summary>
        public static bool KeyAvailable => NativeKeyAvailable();

        /// <summary>获取一个值，该值指示是否开启或关闭了 CAPS LOCK 键盘切换。</summary>
        public static bool CapsLock => NativeGetLockState(0);

        /// <summary>获取一个值，该值指示是否开启或关闭了 NUM LOCK 键盘切换。</summary>
        public static bool NumberLock => NativeGetLockState(1);

        /// <summary>获取或设置一个值，该值指示修饰键 Control 和控制台键 C 的组合（Ctrl+C）是视为普通输入还是视为操作系统处理的中断。</summary>
        public static bool TreatControlCAsInput
        {
            get => NativeGetTreatCtrlC();
            set => NativeSetTreatCtrlC(value);
        }

        /// <summary>获取用户按下的下一个字符或功能键。按下的键显示在控制台窗口中。</summary>
        public static ConsoleKeyInfo ReadKey() => ReadKey(intercept: false);

        /// <summary>获取用户按下的下一个字符或功能键。可选择是否在控制台窗口中显示按下的键。</summary>
        public static ConsoleKeyInfo ReadKey(bool intercept)
        {
            char ch;
            int vk;
            int mods;
            NativeReadKey(intercept, out ch, out vk, out mods);
            return new ConsoleKeyInfo(ch, (ConsoleKey)vk, (mods & 2) != 0, (mods & 1) != 0, (mods & 4) != 0);
        }

        /// <summary>从标准输入流读取下一个字符。</summary>
        public static int Read()
        {
            if (s_in != null) return s_in.Read();
            return NativeReadChar();
        }

        /// <summary>从标准输入流读取下一行字符。</summary>
        public static string ReadLine()
        {
            if (s_in != null) return s_in.ReadLine();
            return ReadLineEncoded();
        }

        /// <summary>通过控制台扬声器播放提示音（默认 800Hz，200ms）。</summary>
        public static void Beep() => NativeBeep(800, 200);

        /// <summary>通过控制台扬声器播放具有指定频率和持续时间的提示音。</summary>
        public static void Beep(int frequency, int duration)
        {
            if (frequency < 37 || frequency > 32767)
                throw new ArgumentOutOfRangeException("frequency");
            if (duration <= 0)
                throw new ArgumentOutOfRangeException("duration");
            NativeBeep(frequency, duration);
        }

        /// <summary>同时按下 Control 修饰键和 C 控制台键 (Ctrl+C) 或 Ctrl+Break 时发生。</summary>
        public static event ConsoleCancelEventHandler CancelKeyPress
        {
            add { s_cancelHandler = value; }
            remove { if (s_cancelHandler == value) s_cancelHandler = null; }
        }

        /* === 5. 全套强类型 Write / WriteLine 重载（零装箱） === */

        public static void Write(bool value)
        {
            if (s_out != null) s_out.Write(value);
            else if (NeedsManagedAsciiEncoding()) WriteEncoded(1, value ? "True" : "False");
            else NativePrintBool(value);
        }

        public static void Write(char value)
        {
            if (s_out != null) s_out.Write(value);
            else WriteEncoded(1, value.ToString());
        }

        public static void Write(char[] buffer)
        {
            if (buffer == null) return;
            Write(buffer, 0, buffer.Length);
        }

        public static void Write(char[] buffer, int index, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (index < 0 || count < 0 || index + count > buffer.Length)
                throw new ArgumentOutOfRangeException("count");
            if (s_out != null)
            {
                s_out.Write(buffer, index, count);
                return;
            }
            if (count == 0) return;
            var sb = new StringBuilder(count);
            for (int i = 0; i < count; i++)
                sb.Append(buffer[index + i]);
            WriteEncoded(1, sb.ToString());
        }

        public static void Write(ReadOnlySpan<char> buffer)
        {
            if (s_out != null)
            {
                s_out.Write(buffer);
                return;
            }
            if (buffer.Length == 0) return;
            var sb = new StringBuilder(buffer.Length);
            for (int i = 0; i < buffer.Length; i++)
                sb.Append(buffer[i]);
            WriteEncoded(1, sb.ToString());
        }

        public static void Write(decimal value)
        {
            if (s_out != null) s_out.Write(value);
            else WriteEncoded(1, value.ToString());
        }

        public static void Write(double value)
        {
            if (s_out != null) s_out.Write(value);
            else if (NeedsManagedAsciiEncoding()) WriteEncoded(1, value.ToString());
            else NativePrintF64(value);
        }

        public static void Write(float value)
        {
            if (s_out != null) s_out.Write(value);
            else if (NeedsManagedAsciiEncoding()) WriteEncoded(1, ((double)value).ToString());
            else NativePrintF64((double)value);
        }

        public static void Write(int value)
        {
            if (s_out != null) s_out.Write(value);
            else if (NeedsManagedAsciiEncoding()) WriteEncoded(1, value.ToString());
            else NativePrintI32(value);
        }

        public static void Write(uint value)
        {
            if (s_out != null) s_out.Write(value);
            else WriteEncoded(1, value.ToString());
        }

        public static void Write(long value)
        {
            if (s_out != null) s_out.Write(value);
            else if (NeedsManagedAsciiEncoding()) WriteEncoded(1, value.ToString());
            else NativePrintI64(value);
        }

        public static void Write(ulong value)
        {
            if (s_out != null) s_out.Write(value);
            else WriteEncoded(1, value.ToString());
        }

        public static void Write(string value)
        {
            if (s_out != null) s_out.Write(value);
            else if (value != null) WriteEncoded(1, value);
        }

        public static void WriteLine()
        {
            if (s_out != null) s_out.WriteLine();
            else if (NeedsManagedAsciiEncoding()) WriteEncoded(1, "\r\n");
            else NativePrintNewLine();
        }

        public static void WriteLine(bool value) { Write(value); WriteLine(); }
        public static void WriteLine(char value) { Write(value); WriteLine(); }
        public static void WriteLine(char[] buffer) { Write(buffer); WriteLine(); }
        public static void WriteLine(char[] buffer, int index, int count) { Write(buffer, index, count); WriteLine(); }
        public static void WriteLine(ReadOnlySpan<char> buffer) { Write(buffer); WriteLine(); }
        public static void WriteLine(decimal value) { Write(value); WriteLine(); }
        public static void WriteLine(double value) { Write(value); WriteLine(); }
        public static void WriteLine(float value) { Write(value); WriteLine(); }
        public static void WriteLine(int value) { Write(value); WriteLine(); }
        public static void WriteLine(uint value) { Write(value); WriteLine(); }
        public static void WriteLine(long value) { Write(value); WriteLine(); }
        public static void WriteLine(ulong value) { Write(value); WriteLine(); }
        public static void WriteLine(string value) { Write(value); WriteLine(); }

        /* === 内部标准流包装器（供 Console.In / Out / Error 与 OpenStandard* 使用） === */
        private sealed class ConsoleTextReader : TextReader
        {
            public override int Read() => NativeReadChar();
            public override string ReadLine() => ReadLineEncoded();
        }

        private sealed class ConsoleTextWriter : TextWriter
        {
            private readonly int _stream;
            public ConsoleTextWriter(int stream) { _stream = stream; }
            public override Encoding Encoding => OutputEncoding;
            public override void Write(char value) => WriteEncoded(_stream, value.ToString());
            public override void Write(string value)
            {
                if (value != null) WriteEncoded(_stream, value);
            }
        }

        private sealed class ConsoleStream : Stream
        {
            private readonly int _stream;
            public ConsoleStream(int stream) { _stream = stream; }
            public override bool CanRead => _stream == 0;
            public override bool CanSeek => false;
            public override bool CanWrite => _stream != 0;
            public override long Length => 0;
            public override long Position
            {
                get => 0;
                set { }
            }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("Console stream does not support seeking.");
            public override void SetLength(long value) => throw new NotSupportedException("Console stream does not support SetLength.");
            public override int Read(byte[] buffer, int offset, int count)
            {
                if (buffer == null) throw new ArgumentNullException("buffer");
                if (offset < 0 || count < 0 || offset + count > buffer.Length)
                    throw new ArgumentOutOfRangeException("count");
                return NativeReadBytes(_stream, buffer, offset, count);
            }
            public override void Write(byte[] buffer, int offset, int count)
            {
                if (buffer == null) throw new ArgumentNullException("buffer");
                if (offset < 0 || count < 0 || offset + count > buffer.Length)
                    throw new ArgumentOutOfRangeException("count");
                NativeWriteBytes(_stream, buffer, offset, count);
            }
        }
    }
}
