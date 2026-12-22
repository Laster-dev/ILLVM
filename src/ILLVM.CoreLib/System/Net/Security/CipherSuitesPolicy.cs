using System.Collections.Generic;

namespace System.Net.Security
{
    public sealed class CipherSuitesPolicy
    {
        private readonly TlsCipherSuite[] _allowedCipherSuites;

        public CipherSuitesPolicy(IEnumerable<TlsCipherSuite> allowedCipherSuites)
        {
            if (allowedCipherSuites == null) throw new ArgumentNullException(nameof(allowedCipherSuites));
            var list = new List<TlsCipherSuite>();
            foreach (TlsCipherSuite suite in allowedCipherSuites)
            {
                list.Add(suite);
            }
            _allowedCipherSuites = list.ToArray();
        }

        public IEnumerable<TlsCipherSuite> AllowedCipherSuites => _allowedCipherSuites;
    }
}
