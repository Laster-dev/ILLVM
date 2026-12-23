using System.Text;
using ILLVM.Compiler.Analysis;
using Mono.Cecil;

namespace ILLVM.Compiler.CodeGen;

/// <summary>LLVM IR 类型属性判断与确定性符号名修饰（Name Mangling）辅助类。</summary>
public static class LlvmTypeMapper
{
    public static bool IsUnsigned(TypeReference type)
    {
        type = TypeLayoutEngine.UnwrapModifiers(type);
        if (type.IsPointer || type is FunctionPointerType)
            return true;
        if ((type.MetadataType == MetadataType.ValueType || type is GenericInstanceType) && type.Resolve() is { IsEnum: true } enumDef)
        {
            var valField = enumDef.Fields.FirstOrDefault(f => !f.IsStatic);
            if (valField != null)
                type = valField.FieldType;
        }
        return type.MetadataType is MetadataType.Boolean or MetadataType.Byte or MetadataType.UInt16
            or MetadataType.Char or MetadataType.UInt32 or MetadataType.UInt64 or MetadataType.UIntPtr;
    }

    public static bool IsFloatingPoint(string llvmType) => llvmType is "float" or "double";

    public static bool IsAggregate(string llvmType) => llvmType.StartsWith("%struct.", StringComparison.Ordinal);

    public static string MangleMethodName(SpecializedMethod method)
    {
        return "illvm_fn_" + SanitizeIdentifier(method.Key);
    }

    public static string MangleStaticFieldName(TypeReference concreteDeclType, FieldDefinition field)
    {
        return "@illvm_sf_" + SanitizeIdentifier($"{GenericContext.FormatTypeKey(concreteDeclType)}__{field.Name}");
    }

    public static string SanitizeIdentifier(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
            sb.Append(char.IsLetterOrDigit(c) ? c : '_');
        return sb.ToString();
    }
}
