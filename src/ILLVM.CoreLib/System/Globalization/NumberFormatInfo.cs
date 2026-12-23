#nullable enable

namespace System.Globalization
{
    public sealed class NumberFormatInfo : IFormatProvider, ICloneable
    {
        private static NumberFormatInfo? s_invariantInfo;

        private int[] _numberGroupSizes = new[] { 3 };
        private int[] _currencyGroupSizes = new[] { 3 };
        private int[] _percentGroupSizes = new[] { 3 };
        private string[] _nativeDigits = new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };

        private string _positiveSign = "+";
        private string _negativeSign = "-";
        private string _numberDecimalSeparator = ".";
        private string _numberGroupSeparator = ",";
        private string _currencySymbol = "\u00A4";
        private string _currencyDecimalSeparator = ".";
        private string _currencyGroupSeparator = ",";
        private string _percentSymbol = "%";
        private string _perMilleSymbol = "\u2030";
        private string _percentDecimalSeparator = ".";
        private string _percentGroupSeparator = ",";
        private string _naNSymbol = "NaN";
        private string _positiveInfinitySymbol = "Infinity";
        private string _negativeInfinitySymbol = "-Infinity";

        private int _numberDecimalDigits = 2;
        private int _currencyDecimalDigits = 2;
        private int _percentDecimalDigits = 2;

        private int _currencyPositivePattern = 0;
        private int _currencyNegativePattern = 0;
        private int _numberNegativePattern = 1;
        private int _percentPositivePattern = 0;
        private int _percentNegativePattern = 0;

        private DigitShapes _digitSubstitution = DigitShapes.None;
        private bool _isReadOnly;

        public NumberFormatInfo()
        {
        }

        private NumberFormatInfo(bool isReadOnly)
        {
            _isReadOnly = isReadOnly;
        }

        private void VerifyWritable()
        {
            if (_isReadOnly)
            {
                throw new InvalidOperationException("Instance is read-only.");
            }
        }

        private static int[] CheckGroupSizes(int[] value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            int[] copy = new int[value.Length];
            for (int i = 0; i < value.Length; i++)
            {
                int size = value[i];
                if (size < 0 || size > 9)
                {
                    throw new ArgumentException("Group size must be between 0 and 9.", nameof(value));
                }

                if (i > 0 && size == 0)
                {
                    throw new ArgumentException("Only the last group size can be zero.", nameof(value));
                }

                copy[i] = size;
            }

            return copy;
        }

        private static void CheckDigits(int value, string paramName)
        {
            if (value < 0 || value > 99)
            {
                throw new ArgumentOutOfRangeException(paramName);
            }
        }

        private static void CheckPattern(int value, int maxValue, string paramName)
        {
            if (value < 0 || value > maxValue)
            {
                throw new ArgumentOutOfRangeException(paramName);
            }
        }

        public static NumberFormatInfo InvariantInfo
        {
            get
            {
                NumberFormatInfo? info = s_invariantInfo;
                if (info == null)
                {
                    info = new NumberFormatInfo(isReadOnly: true);
                    s_invariantInfo = info;
                }

                return info;
            }
        }

        public static NumberFormatInfo CurrentInfo
        {
            get
            {
                return InvariantInfo;
            }
        }

        public static NumberFormatInfo GetInstance(IFormatProvider? formatProvider)
        {
            if (formatProvider is NumberFormatInfo nfi)
            {
                return nfi;
            }

            if (formatProvider != null)
            {
                object? service = formatProvider.GetFormat(typeof(NumberFormatInfo));
                if (service is NumberFormatInfo providerNfi)
                {
                    return providerNfi;
                }
            }

            return CurrentInfo;
        }

        public static NumberFormatInfo ReadOnly(NumberFormatInfo nfi)
        {
            if (nfi == null)
            {
                throw new ArgumentNullException(nameof(nfi));
            }

            if (nfi.IsReadOnly)
            {
                return nfi;
            }

            NumberFormatInfo copy = (NumberFormatInfo)nfi.Clone();
            copy._isReadOnly = true;
            return copy;
        }

        public bool IsReadOnly => _isReadOnly;

        public int CurrencyDecimalDigits
        {
            get => _currencyDecimalDigits;
            set
            {
                VerifyWritable();
                CheckDigits(value, nameof(value));
                _currencyDecimalDigits = value;
            }
        }

        public string CurrencyDecimalSeparator
        {
            get => _currencyDecimalSeparator;
            set
            {
                VerifyWritable();
                _currencyDecimalSeparator = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public string CurrencyGroupSeparator
        {
            get => _currencyGroupSeparator;
            set
            {
                VerifyWritable();
                _currencyGroupSeparator = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public int[] CurrencyGroupSizes
        {
            get => (int[])_currencyGroupSizes.Clone();
            set
            {
                VerifyWritable();
                _currencyGroupSizes = CheckGroupSizes(value);
            }
        }

        public int CurrencyNegativePattern
        {
            get => _currencyNegativePattern;
            set
            {
                VerifyWritable();
                CheckPattern(value, 15, nameof(value));
                _currencyNegativePattern = value;
            }
        }

        public int CurrencyPositivePattern
        {
            get => _currencyPositivePattern;
            set
            {
                VerifyWritable();
                CheckPattern(value, 3, nameof(value));
                _currencyPositivePattern = value;
            }
        }

        public string CurrencySymbol
        {
            get => _currencySymbol;
            set
            {
                VerifyWritable();
                _currencySymbol = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public DigitShapes DigitSubstitution
        {
            get => _digitSubstitution;
            set
            {
                VerifyWritable();
                _digitSubstitution = value;
            }
        }

        public string NaNSymbol
        {
            get => _naNSymbol;
            set
            {
                VerifyWritable();
                _naNSymbol = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public string[] NativeDigits
        {
            get => (string[])_nativeDigits.Clone();
            set
            {
                VerifyWritable();
                if (value == null)
                {
                    throw new ArgumentNullException(nameof(value));
                }

                if (value.Length != 10)
                {
                    throw new ArgumentException("NativeDigits must contain exactly 10 elements.", nameof(value));
                }

                string[] copy = new string[10];
                for (int i = 0; i < 10; i++)
                {
                    copy[i] = value[i] ?? throw new ArgumentNullException(nameof(value));
                }

                _nativeDigits = copy;
            }
        }

        public string NegativeInfinitySymbol
        {
            get => _negativeInfinitySymbol;
            set
            {
                VerifyWritable();
                _negativeInfinitySymbol = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public string NegativeSign
        {
            get => _negativeSign;
            set
            {
                VerifyWritable();
                _negativeSign = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public int NumberDecimalDigits
        {
            get => _numberDecimalDigits;
            set
            {
                VerifyWritable();
                CheckDigits(value, nameof(value));
                _numberDecimalDigits = value;
            }
        }

        public string NumberDecimalSeparator
        {
            get => _numberDecimalSeparator;
            set
            {
                VerifyWritable();
                _numberDecimalSeparator = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public string NumberGroupSeparator
        {
            get => _numberGroupSeparator;
            set
            {
                VerifyWritable();
                _numberGroupSeparator = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public int[] NumberGroupSizes
        {
            get => (int[])_numberGroupSizes.Clone();
            set
            {
                VerifyWritable();
                _numberGroupSizes = CheckGroupSizes(value);
            }
        }

        public int NumberNegativePattern
        {
            get => _numberNegativePattern;
            set
            {
                VerifyWritable();
                CheckPattern(value, 4, nameof(value));
                _numberNegativePattern = value;
            }
        }

        public int PercentDecimalDigits
        {
            get => _percentDecimalDigits;
            set
            {
                VerifyWritable();
                CheckDigits(value, nameof(value));
                _percentDecimalDigits = value;
            }
        }

        public string PercentDecimalSeparator
        {
            get => _percentDecimalSeparator;
            set
            {
                VerifyWritable();
                _percentDecimalSeparator = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public string PercentGroupSeparator
        {
            get => _percentGroupSeparator;
            set
            {
                VerifyWritable();
                _percentGroupSeparator = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public int[] PercentGroupSizes
        {
            get => (int[])_percentGroupSizes.Clone();
            set
            {
                VerifyWritable();
                _percentGroupSizes = CheckGroupSizes(value);
            }
        }

        public int PercentNegativePattern
        {
            get => _percentNegativePattern;
            set
            {
                VerifyWritable();
                CheckPattern(value, 11, nameof(value));
                _percentNegativePattern = value;
            }
        }

        public int PercentPositivePattern
        {
            get => _percentPositivePattern;
            set
            {
                VerifyWritable();
                CheckPattern(value, 3, nameof(value));
                _percentPositivePattern = value;
            }
        }

        public string PercentSymbol
        {
            get => _percentSymbol;
            set
            {
                VerifyWritable();
                _percentSymbol = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public string PerMilleSymbol
        {
            get => _perMilleSymbol;
            set
            {
                VerifyWritable();
                _perMilleSymbol = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public string PositiveInfinitySymbol
        {
            get => _positiveInfinitySymbol;
            set
            {
                VerifyWritable();
                _positiveInfinitySymbol = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public string PositiveSign
        {
            get => _positiveSign;
            set
            {
                VerifyWritable();
                _positiveSign = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public object Clone()
        {
            NumberFormatInfo copy = new NumberFormatInfo();
            copy._numberGroupSizes = (int[])_numberGroupSizes.Clone();
            copy._currencyGroupSizes = (int[])_currencyGroupSizes.Clone();
            copy._percentGroupSizes = (int[])_percentGroupSizes.Clone();
            copy._nativeDigits = (string[])_nativeDigits.Clone();

            copy._positiveSign = _positiveSign;
            copy._negativeSign = _negativeSign;
            copy._numberDecimalSeparator = _numberDecimalSeparator;
            copy._numberGroupSeparator = _numberGroupSeparator;
            copy._currencySymbol = _currencySymbol;
            copy._currencyDecimalSeparator = _currencyDecimalSeparator;
            copy._currencyGroupSeparator = _currencyGroupSeparator;
            copy._percentSymbol = _percentSymbol;
            copy._perMilleSymbol = _perMilleSymbol;
            copy._percentDecimalSeparator = _percentDecimalSeparator;
            copy._percentGroupSeparator = _percentGroupSeparator;
            copy._naNSymbol = _naNSymbol;
            copy._positiveInfinitySymbol = _positiveInfinitySymbol;
            copy._negativeInfinitySymbol = _negativeInfinitySymbol;

            copy._numberDecimalDigits = _numberDecimalDigits;
            copy._currencyDecimalDigits = _currencyDecimalDigits;
            copy._percentDecimalDigits = _percentDecimalDigits;

            copy._currencyPositivePattern = _currencyPositivePattern;
            copy._currencyNegativePattern = _currencyNegativePattern;
            copy._numberNegativePattern = _numberNegativePattern;
            copy._percentPositivePattern = _percentPositivePattern;
            copy._percentNegativePattern = _percentNegativePattern;

            copy._digitSubstitution = _digitSubstitution;
            copy._isReadOnly = false;
            return copy;
        }

        public object? GetFormat(Type? formatType)
        {
            return formatType == typeof(NumberFormatInfo) ? this : null;
        }
    }
}