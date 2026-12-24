using System.Text;
using Mono.Cecil;

namespace ILLVM.Compiler.Analysis;

/// <summary>
/// 泛型单态化替换上下文：记录当前特化类型与特化方法的具体类型实参，
/// 用于将 IL 中的开放泛型参数（!0 / !!0）替换为具体类型。
/// </summary>
public sealed class GenericContext
{
    public static readonly GenericContext Empty = new([], []);

    public TypeReference[] TypeArgs { get; }
    public TypeReference[] MethodArgs { get; }

    public GenericContext(TypeReference[] typeArgs, TypeReference[] methodArgs)
    {
        TypeArgs = typeArgs;
        MethodArgs = methodArgs;
    }

    /// <summary>递归将开放类型引用中的所有泛型参数替换为当前上下文中的具体类型。</summary>
    public TypeReference Substitute(TypeReference type)
    {
        if (type is GenericParameter gp)
        {
            if (gp.Type == GenericParameterType.Type)
                return gp.Position < TypeArgs.Length ? TypeArgs[gp.Position] : type;
            return gp.Position < MethodArgs.Length ? MethodArgs[gp.Position] : type;
        }

        if (type is PinnedType pinned)
        {
            var elem = Substitute(pinned.ElementType);
            return ReferenceEquals(elem, pinned.ElementType) ? type : new PinnedType(elem);
        }

        if (type is RequiredModifierType reqMod)
        {
            var elem = Substitute(reqMod.ElementType);
            var mod = Substitute(reqMod.ModifierType);
            return ReferenceEquals(elem, reqMod.ElementType) && ReferenceEquals(mod, reqMod.ModifierType)
                ? type
                : new RequiredModifierType(mod, elem);
        }

        if (type is OptionalModifierType optMod)
        {
            var elem = Substitute(optMod.ElementType);
            var mod = Substitute(optMod.ModifierType);
            return ReferenceEquals(elem, optMod.ElementType) && ReferenceEquals(mod, optMod.ModifierType)
                ? type
                : new OptionalModifierType(mod, elem);
        }

        if (type is FunctionPointerType fnPtr)
        {
            var newRet = Substitute(fnPtr.ReturnType);
            bool changed = !ReferenceEquals(newRet, fnPtr.ReturnType);
            var newParams = new List<ParameterDefinition>(fnPtr.Parameters.Count);
            foreach (var p in fnPtr.Parameters)
            {
                var newPt = Substitute(p.ParameterType);
                if (!ReferenceEquals(newPt, p.ParameterType))
                    changed = true;
                newParams.Add(new ParameterDefinition(p.Name, p.Attributes, newPt));
            }
            if (!changed) return type;
            var copy = new FunctionPointerType
            {
                ReturnType = newRet,
                HasThis = fnPtr.HasThis,
                ExplicitThis = fnPtr.ExplicitThis,
                CallingConvention = fnPtr.CallingConvention
            };
            foreach (var np in newParams)
                copy.Parameters.Add(np);
            return copy;
        }

        if (type is ByReferenceType byRef)
        {
            var elem = Substitute(byRef.ElementType);
            return ReferenceEquals(elem, byRef.ElementType) ? type : new ByReferenceType(elem);
        }

        if (type is PointerType ptr)
        {
            var elem = Substitute(ptr.ElementType);
            return ReferenceEquals(elem, ptr.ElementType) ? type : new PointerType(elem);
        }

        if (type is ArrayType arr)
        {
            var elem = Substitute(arr.ElementType);
            return ReferenceEquals(elem, arr.ElementType) ? type : new ArrayType(elem, arr.Rank);
        }

        if (type is GenericInstanceType git)
        {
            var newGit = new GenericInstanceType(git.ElementType);
            foreach (var arg in git.GenericArguments)
                newGit.GenericArguments.Add(Substitute(arg));
            return newGit;
        }

        return type;
    }

    public static TypeReference[] ExtractTypeArgs(TypeReference type)
    {
        type = TypeLayoutEngine.UnwrapModifiers(type);
        if (type is GenericInstanceType git)
            return git.GenericArguments.ToArray();
        return [];
    }

    public static string FormatTypeKey(TypeReference type)
    {
        type = TypeLayoutEngine.UnwrapModifiers(type);
        if (type is ArrayType arr)
            return $"{FormatTypeKey(arr.ElementType)}[]";
        if (type is ByReferenceType byRef)
            return $"{FormatTypeKey(byRef.ElementType)}&";
        if (type is PointerType ptr)
            return $"{FormatTypeKey(ptr.ElementType)}*";
        if (type is FunctionPointerType fnPtr)
        {
            var sb = new StringBuilder("fnptr(");
            for (int i = 0; i < fnPtr.Parameters.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(FormatTypeKey(fnPtr.Parameters[i].ParameterType));
            }
            sb.Append(")->");
            sb.Append(FormatTypeKey(fnPtr.ReturnType));
            return sb.ToString();
        }
        if (type is GenericInstanceType git)
        {
            var sb = new StringBuilder(git.ElementType.FullName);
            sb.Append('<');
            for (int i = 0; i < git.GenericArguments.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(FormatTypeKey(git.GenericArguments[i]));
            }
            sb.Append('>');
            return sb.ToString();
        }
        return type.FullName;
    }
}

public sealed class SpecializedType
{
    public TypeDefinition Definition { get; }
    public TypeReference[] TypeArgs { get; }
    public GenericContext Context { get; }
    public string Key { get; }

    public SpecializedType(TypeDefinition def, TypeReference[] typeArgs)
    {
        Definition = def;
        TypeArgs = typeArgs;
        Context = new GenericContext(typeArgs, []);
        Key = typeArgs.Length == 0
            ? def.FullName
            : $"{def.FullName}<{string.Join(",", typeArgs.Select(GenericContext.FormatTypeKey))}>";
    }
}

public sealed class SpecializedMethod
{
    public MethodDefinition Definition { get; }
    public TypeReference[] TypeArgs { get; }
    public TypeReference[] MethodArgs { get; }
    public GenericContext Context { get; }
    public string Key { get; }

    public SpecializedMethod(MethodDefinition def, TypeReference[] typeArgs, TypeReference[] methodArgs)
    {
        Definition = def;
        TypeArgs = typeArgs;
        MethodArgs = methodArgs;
        Context = new GenericContext(typeArgs, methodArgs);

        var sb = new StringBuilder();
        sb.Append(def.DeclaringType.FullName);
        if (typeArgs.Length > 0)
            sb.Append('<').Append(string.Join(",", typeArgs.Select(GenericContext.FormatTypeKey))).Append('>');
        sb.Append("::").Append(def.Name);
        if (methodArgs.Length > 0)
            sb.Append('<').Append(string.Join(",", methodArgs.Select(GenericContext.FormatTypeKey))).Append('>');
        sb.Append('(');
        for (int i = 0; i < def.Parameters.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(GenericContext.FormatTypeKey(Context.Substitute(def.Parameters[i].ParameterType)));
        }
        sb.Append(')');
        if (def.Name is "op_Explicit" or "op_Implicit" or "op_CheckedExplicit")
            sb.Append("->").Append(GenericContext.FormatTypeKey(Context.Substitute(def.ReturnType)));
        Key = sb.ToString();
    }
}
