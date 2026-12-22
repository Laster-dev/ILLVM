namespace System.Security.Cryptography
{
    public abstract class KeyedHashAlgorithm : HashAlgorithm
    {
        protected byte[] KeyValue;

        protected KeyedHashAlgorithm() { }

        public virtual byte[] Key
        {
            get => (byte[])KeyValue?.Clone();
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                KeyValue = (byte[])value.Clone();
            }
        }

        public static new KeyedHashAlgorithm Create() => new HMACSHA1();

        public static new KeyedHashAlgorithm Create(string algName)
        {
            if (algName == null) throw new ArgumentNullException("algName");
            switch (algName)
            {
                case "HMACSHA1":
                case "System.Security.Cryptography.HMACSHA1":
                    return new HMACSHA1();
                case "HMACSHA256":
                case "System.Security.Cryptography.HMACSHA256":
                    return new HMACSHA256();
                case "HMACSHA512":
                case "System.Security.Cryptography.HMACSHA512":
                    return new HMACSHA512();
                default:
                    return null;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && KeyValue != null)
            {
                CryptographicOperations.ZeroMemory(KeyValue);
                KeyValue = null;
            }
            base.Dispose(disposing);
        }
    }

    public abstract class HMAC : KeyedHashAlgorithm
    {
        private string _hashName;

        protected HMAC() { }

        public override byte[] Key
        {
            get => base.Key;
            set => base.Key = value;
        }

        public string HashName
        {
            get => _hashName;
            set => _hashName = value;
        }

        public static new HMAC Create() => new HMACSHA1();

        public static new HMAC Create(string algorithmName)
        {
            if (algorithmName == null) throw new ArgumentNullException("algorithmName");
            switch (algorithmName)
            {
                case "HMACSHA1":
                case "System.Security.Cryptography.HMACSHA1":
                    return new HMACSHA1();
                case "HMACSHA256":
                case "System.Security.Cryptography.HMACSHA256":
                    return new HMACSHA256();
                case "HMACSHA512":
                case "System.Security.Cryptography.HMACSHA512":
                    return new HMACSHA512();
                default:
                    return null;
            }
        }

        public override void Initialize()
        {
            HashValue = null;
        }
    }
}
