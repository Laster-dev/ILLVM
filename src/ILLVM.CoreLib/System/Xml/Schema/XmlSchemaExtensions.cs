// System/Xml/Schema/XmlSchemaExtensions.cs

#nullable enable

using System.Collections.Generic;
using System.Xml.Linq;

namespace System.Xml.Schema
{
    public enum XmlSeverityType
    {
        Error = 0,
        Warning = 1
    }

    public enum XmlSchemaValidity
    {
        NotKnown = 0,
        Valid = 1,
        Invalid = 2
    }

    public class ValidationEventArgs : EventArgs
    {
        private readonly Exception _exception;
        private readonly XmlSeverityType _severity;

        protected internal ValidationEventArgs(Exception ex)
        {
            _exception = ex ?? throw new ArgumentNullException(nameof(ex));
            _severity = XmlSeverityType.Error;
        }

        protected internal ValidationEventArgs(Exception ex, XmlSeverityType severity)
        {
            _exception = ex ?? throw new ArgumentNullException(nameof(ex));
            _severity = severity;
        }

        public Exception Exception => _exception;

        public string Message => _exception.Message;

        public XmlSeverityType Severity => _severity;
    }

    public delegate void ValidationEventHandler(object? sender, ValidationEventArgs e);

    public interface IXmlSchemaInfo
    {
        XmlSchemaValidity Validity { get; }
        bool IsDefault { get; }
        bool IsNil { get; }
        XmlSchemaSimpleType? MemberType { get; }
        XmlSchemaType? SchemaType { get; }
        XmlSchemaElement? SchemaElement { get; }
        XmlSchemaAttribute? SchemaAttribute { get; }
    }

    public abstract class XmlSchemaObject
    {
        public int LineNumber { get; set; }
        public int LinePosition { get; set; }
        public string? SourceUri { get; set; }
        public XmlSchemaObject? Parent { get; set; }
        public IDictionary<string, string>? Namespaces { get; set; }
    }

    public class XmlSchemaAnnotated : XmlSchemaObject
    {
        public string? Id { get; set; }
    }

    public class XmlSchemaType : XmlSchemaAnnotated
    {
        public string? Name { get; set; }
        public XmlQualifiedName QualifiedName { get; protected set; } = XmlQualifiedName.Empty;
        public object? BaseXmlSchemaType { get; protected set; }
        public XmlTypeCode TypeCode { get; protected set; }
    }

    public class XmlSchemaSimpleType : XmlSchemaType
    {
    }

    public class XmlSchemaElement : XmlSchemaAnnotated
    {
        public string? Name { get; set; }
        public XmlQualifiedName QualifiedName { get; protected set; } = XmlQualifiedName.Empty;
        public XmlSchemaType? ElementSchemaType { get; protected set; }
        public bool IsNillable { get; set; }
    }

    public class XmlSchemaAttribute : XmlSchemaAnnotated
    {
        public string? Name { get; set; }
        public XmlQualifiedName QualifiedName { get; protected set; } = XmlQualifiedName.Empty;
        public XmlSchemaSimpleType? AttributeSchemaType { get; protected set; }
    }

    public enum XmlTypeCode
    {
        None = 0,
        Item = 1,
        AnyAtomicType = 2,
        String = 18,
        Boolean = 19,
        Decimal = 20,
        Float = 21,
        Double = 22,
        DateTime = 28,
        Integer = 36,
        Int = 43,
        Long = 42,
        Short = 44,
        Byte = 45,
    }

    public readonly struct XmlQualifiedName : IEquatable<XmlQualifiedName>
    {
        public static readonly XmlQualifiedName Empty = new XmlQualifiedName(string.Empty, string.Empty);

        private readonly string _name;
        private readonly string _ns;

        public XmlQualifiedName(string? name)
            : this(name, string.Empty)
        {
        }

        public XmlQualifiedName(string? name, string? ns)
        {
            _name = name ?? string.Empty;
            _ns = ns ?? string.Empty;
        }

        public string Name => _name;
        public string Namespace => _ns;
        public bool IsEmpty => _name.Length == 0 && _ns.Length == 0;

        public bool Equals(XmlQualifiedName other) => _name == other._name && _ns == other._ns;
        public override bool Equals(object? obj) => obj is XmlQualifiedName other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(_name, _ns);
        public override string ToString() => _ns.Length == 0 ? _name : string.Concat("{", _ns, "}", _name);

        public static bool operator ==(XmlQualifiedName a, XmlQualifiedName b) => a.Equals(b);
        public static bool operator !=(XmlQualifiedName a, XmlQualifiedName b) => !a.Equals(b);
    }

    public class XmlSchemaException : Exception
    {
        public XmlSchemaException() : base() { }
        public XmlSchemaException(string? message) : base(message) { }
        public XmlSchemaException(string? message, Exception? innerException) : base(message, innerException) { }
        public int LineNumber { get; protected set; }
        public int LinePosition { get; protected set; }
        public string? SourceUri { get; protected set; }
    }

    public class XmlSchemaValidationException : XmlSchemaException
    {
        public XmlSchemaValidationException() : base() { }
        public XmlSchemaValidationException(string? message) : base(message) { }
        public XmlSchemaValidationException(string? message, Exception? innerException) : base(message, innerException) { }
    }

    public class XmlSchemaSet
    {
        private readonly List<string> _targetNamespaces = new List<string>();
        private readonly List<XmlSchemaObject> _schemas = new List<XmlSchemaObject>();
        private bool _isCompiled;

        public int Count => _schemas.Count;

        public bool IsCompiled => _isCompiled;

        public XmlSchemaObject? Add(string? targetNamespace, string schemaUri)
        {
            if (schemaUri is null)
                throw new ArgumentNullException(nameof(schemaUri));

            string ns = targetNamespace ?? string.Empty;
            if (!_targetNamespaces.Contains(ns))
                _targetNamespaces.Add(ns);

            var placeholder = new XmlSchemaSetEntry { SourceUri = schemaUri };
            _schemas.Add(placeholder);
            _isCompiled = false;
            return placeholder;
        }

        public bool Contains(string? targetNamespace)
        {
            return _targetNamespaces.Contains(targetNamespace ?? string.Empty);
        }

        public bool Contains(XmlSchemaObject? schema)
        {
            return schema is not null && _schemas.Contains(schema);
        }

        public XmlSchemaObject? Remove(XmlSchemaObject? schema)
        {
            if (schema is null)
                return null;

            if (_schemas.Remove(schema))
            {
                _isCompiled = false;
                return schema;
            }

            return null;
        }

        public void Clear()
        {
            _targetNamespaces.Clear();
            _schemas.Clear();
            _isCompiled = false;
        }

        public void Compile()
        {
            _isCompiled = true;
        }

        private sealed class XmlSchemaSetEntry : XmlSchemaObject
        {
        }
    }

    public static class Extensions
    {
        private sealed class SchemaInfo : IXmlSchemaInfo
        {
            public XmlSchemaValidity Validity { get; init; }
            public bool IsDefault { get; init; }
            public bool IsNil { get; init; }
            public XmlSchemaSimpleType? MemberType { get; init; }
            public XmlSchemaType? SchemaType { get; init; }
            public XmlSchemaElement? SchemaElement { get; init; }
            public XmlSchemaAttribute? SchemaAttribute { get; init; }
        }

        public static IXmlSchemaInfo? GetSchemaInfo(this XAttribute source)
        {
            if (source is null)
                throw new ArgumentNullException(nameof(source));

            return source.Annotation<IXmlSchemaInfo>();
        }

        public static IXmlSchemaInfo? GetSchemaInfo(this XElement source)
        {
            if (source is null)
                throw new ArgumentNullException(nameof(source));

            return source.Annotation<IXmlSchemaInfo>();
        }

        public static void Validate(
            this XAttribute source,
            XmlSchemaObject? partialValidationType,
            XmlSchemaSet schemas,
            ValidationEventHandler? validationEventHandler)
        {
            Validate(source, partialValidationType, schemas, validationEventHandler, addSchemaInfo: false);
        }

        public static void Validate(
            this XAttribute source,
            XmlSchemaObject? partialValidationType,
            XmlSchemaSet schemas,
            ValidationEventHandler? validationEventHandler,
            bool addSchemaInfo)
        {
            if (source is null)
                throw new ArgumentNullException(nameof(source));
            if (schemas is null)
                throw new ArgumentNullException(nameof(schemas));

            EnsureCompiled(schemas);

            if (partialValidationType is not null && partialValidationType is not XmlSchemaAttribute)
            {
                ReportValidationError(
                    source,
                    validationEventHandler,
                    new XmlSchemaValidationException("Partial validation type for XAttribute must be XmlSchemaAttribute."));
            }

            if (addSchemaInfo)
            {
                source.RemoveAnnotations<IXmlSchemaInfo>();
                source.AddAnnotation(new SchemaInfo
                {
                    Validity = XmlSchemaValidity.Valid,
                    SchemaAttribute = partialValidationType as XmlSchemaAttribute,
                    MemberType = (partialValidationType as XmlSchemaAttribute)?.AttributeSchemaType
                });
            }
        }

        public static void Validate(
            this XDocument source,
            XmlSchemaSet schemas,
            ValidationEventHandler? validationEventHandler)
        {
            Validate(source, schemas, validationEventHandler, addSchemaInfo: false);
        }

        public static void Validate(
            this XDocument source,
            XmlSchemaSet schemas,
            ValidationEventHandler? validationEventHandler,
            bool addSchemaInfo)
        {
            if (source is null)
                throw new ArgumentNullException(nameof(source));
            if (schemas is null)
                throw new ArgumentNullException(nameof(schemas));

            EnsureCompiled(schemas);

            XElement? root = source.Root;
            if (root is null)
            {
                ReportValidationError(
                    source,
                    validationEventHandler,
                    new XmlSchemaValidationException("Document does not have a root element."));
                return;
            }

            Validate(root, partialValidationType: null, schemas, validationEventHandler, addSchemaInfo);
        }

        public static void Validate(
            this XElement source,
            XmlSchemaObject? partialValidationType,
            XmlSchemaSet schemas,
            ValidationEventHandler? validationEventHandler)
        {
            Validate(source, partialValidationType, schemas, validationEventHandler, addSchemaInfo: false);
        }

        public static void Validate(
            this XElement source,
            XmlSchemaObject? partialValidationType,
            XmlSchemaSet schemas,
            ValidationEventHandler? validationEventHandler,
            bool addSchemaInfo)
        {
            if (source is null)
                throw new ArgumentNullException(nameof(source));
            if (schemas is null)
                throw new ArgumentNullException(nameof(schemas));

            EnsureCompiled(schemas);

            if (partialValidationType is not null &&
                partialValidationType is not XmlSchemaElement &&
                partialValidationType is not XmlSchemaType)
            {
                ReportValidationError(
                    source,
                    validationEventHandler,
                    new XmlSchemaValidationException("Partial validation type for XElement must be XmlSchemaElement or XmlSchemaType."));
            }

            if (addSchemaInfo)
            {
                ApplyElementSchemaInfo(source, partialValidationType);
            }
        }

        private static void EnsureCompiled(XmlSchemaSet schemas)
        {
            if (!schemas.IsCompiled)
            {
                schemas.Compile();
            }
        }

        private static void ApplyElementSchemaInfo(XElement element, XmlSchemaObject? partialValidationType)
        {
            element.RemoveAnnotations<IXmlSchemaInfo>();
            element.AddAnnotation(new SchemaInfo
            {
                Validity = XmlSchemaValidity.Valid,
                SchemaElement = partialValidationType as XmlSchemaElement,
                SchemaType = partialValidationType as XmlSchemaType ?? (partialValidationType as XmlSchemaElement)?.ElementSchemaType
            });

            foreach (XAttribute attr in element.Attributes())
            {
                if (attr.IsNamespaceDeclaration)
                    continue;

                attr.RemoveAnnotations<IXmlSchemaInfo>();
                attr.AddAnnotation(new SchemaInfo
                {
                    Validity = XmlSchemaValidity.Valid
                });
            }

            foreach (XElement child in element.Elements())
            {
                ApplyElementSchemaInfo(child, partialValidationType: null);
            }
        }

        private static void ReportValidationError(
            object sender,
            ValidationEventHandler? handler,
            XmlSchemaValidationException exception)
        {
            if (handler is not null)
            {
                handler(sender, new ValidationEventArgs(exception, XmlSeverityType.Error));
                return;
            }

            throw exception;
        }
    }
}