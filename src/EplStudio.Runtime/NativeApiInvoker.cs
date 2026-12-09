using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;

namespace EplStudio.Runtime;

/// <summary>调用已加载原生库中的导出函数。调用方必须提供与 API ABI 完全匹配的类型声明。</summary>
public static class NativeApiInvoker
{
    private const int MaximumArgumentCount = 32;
    private static readonly ConcurrentDictionary<string, IntPtr> Libraries = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, Func<IntPtr, object?[], object?>> CallStubs = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Type> NativeDelegateTypes = new(StringComparer.Ordinal);
    private static readonly AssemblyBuilder DelegateAssembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("EplNativeApiDelegates"), AssemblyBuilderAccess.Run);
    private static readonly ModuleBuilder DelegateModule = DelegateAssembly.DefineDynamicModule("EplNativeApiDelegates");
    private static readonly object DelegateTypeLock = new();
    private static int _nextDelegateTypeId;

    /// <summary>
    /// 调用原生 API。typedArguments 按“参数类型, 参数值”成对提供；字符串参数按 UTF-16 临时分配。
    /// </summary>
    public static object? Invoke(string libraryName, string functionName, string returnType, params object?[] typedArguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(libraryName);
        ArgumentException.ThrowIfNullOrWhiteSpace(functionName);
        ArgumentException.ThrowIfNullOrWhiteSpace(returnType);
        ArgumentNullException.ThrowIfNull(typedArguments);
        if (typedArguments.Length % 2 != 0)
            throw new ArgumentException("原生 API 参数必须按“类型, 值”成对提供。", nameof(typedArguments));

        int argumentCount = typedArguments.Length / 2;
        if (argumentCount > MaximumArgumentCount)
            throw new ArgumentOutOfRangeException(nameof(typedArguments), $"原生 API 最多支持 {MaximumArgumentCount} 个参数。");

        NativeType result = ResolveType(returnType, isReturn: true);
        var parameters = new NativeType[argumentCount];
        var nativeArguments = new object?[argumentCount];
        var allocatedStrings = new List<IntPtr>();
        try
        {
            for (int i = 0; i < argumentCount; i++)
            {
                if (typedArguments[i * 2] is not string typeName)
                    throw new ArgumentException($"第 {i + 1} 个原生 API 参数的类型必须是字符串。", nameof(typedArguments));
                NativeType parameter = ResolveType(typeName, isReturn: false);
                parameters[i] = parameter;
                object? value = typedArguments[i * 2 + 1];
                if (parameter.IsWideString)
                {
                    IntPtr textPointer = Marshal.StringToHGlobalUni(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
                    allocatedStrings.Add(textPointer);
                    nativeArguments[i] = textPointer;
                }
                else if (parameter.IsBoolean)
                {
                    nativeArguments[i] = Convert.ToBoolean(value, CultureInfo.InvariantCulture) ? 1 : 0;
                }
                else if (parameter.ClrType == typeof(IntPtr))
                {
                    nativeArguments[i] = ToPointer(value);
                }
                else
                {
                    nativeArguments[i] = Convert.ChangeType(value, parameter.ClrType, CultureInfo.InvariantCulture);
                }
            }

            IntPtr library = Libraries.GetOrAdd(libraryName, NativeLibrary.Load);
            IntPtr function = NativeLibrary.GetExport(library, functionName);
            string signatureKey = $"{result.ClrType.AssemblyQualifiedName ?? result.ClrType.FullName}|{string.Join("|", parameters.Select(parameter => parameter.ClrType.AssemblyQualifiedName ?? parameter.ClrType.FullName))}";
            Func<IntPtr, object?[], object?> stub = CallStubs.GetOrAdd(signatureKey, _ => CreateCallStub(result.ClrType, parameters));
            object? resultValue = stub(function, nativeArguments);
            if (result.IsBoolean) return Convert.ToInt32(resultValue, CultureInfo.InvariantCulture) != 0;
            if (result.IsWideString)
            {
                IntPtr textPointer = resultValue is IntPtr pointer ? pointer : IntPtr.Zero;
                return textPointer == IntPtr.Zero ? string.Empty : Marshal.PtrToStringUni(textPointer) ?? string.Empty;
            }
            return resultValue;
        }
        finally
        {
            foreach (IntPtr pointer in allocatedStrings) Marshal.FreeHGlobal(pointer);
        }
    }

    private static Func<IntPtr, object?[], object?> CreateCallStub(Type returnType, IReadOnlyList<NativeType> parameters)
    {
        Type[] parameterTypes = parameters.Select(parameter => parameter.ClrType).ToArray();
        string signatureKey = $"{returnType.AssemblyQualifiedName ?? returnType.FullName}|{string.Join("|", parameterTypes.Select(type => type.AssemblyQualifiedName ?? type.FullName))}";
        Type delegateType = NativeDelegateTypes.GetOrAdd(signatureKey, _ => CreateNativeDelegateType(returnType, parameterTypes));
        var method = new DynamicMethod("EplNativeApiCall", typeof(object), new[] { typeof(IntPtr), typeof(object[]) },
            typeof(NativeApiInvoker).Module, skipVisibility: true);
        ILGenerator il = method.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldtoken, delegateType);
        il.Emit(OpCodes.Call, typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle))!);
        il.Emit(OpCodes.Call, typeof(Marshal).GetMethod(nameof(Marshal.GetDelegateForFunctionPointer), new[] { typeof(IntPtr), typeof(Type) })!);
        il.Emit(OpCodes.Castclass, delegateType);
        for (int i = 0; i < parameterTypes.Length; i++)
        {
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldc_I4, i);
            il.Emit(OpCodes.Ldelem_Ref);
            il.Emit(OpCodes.Unbox_Any, parameterTypes[i]);
        }
        il.Emit(OpCodes.Callvirt, delegateType.GetMethod("Invoke")!);
        if (returnType == typeof(void))
        {
            il.Emit(OpCodes.Ldnull);
        }
        else if (returnType.IsValueType)
        {
            il.Emit(OpCodes.Box, returnType);
        }
        il.Emit(OpCodes.Ret);
        return method.CreateDelegate<Func<IntPtr, object?[], object?>>();
    }

    private static Type CreateNativeDelegateType(Type returnType, Type[] parameterTypes)
    {
        lock (DelegateTypeLock)
        {
            string name = $"EplNativeApiDelegate{Interlocked.Increment(ref _nextDelegateTypeId)}";
            TypeBuilder type = DelegateModule.DefineType(name,
                TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class | TypeAttributes.AnsiClass | TypeAttributes.AutoClass,
                typeof(MulticastDelegate));
            ConstructorInfo attributeConstructor = typeof(UnmanagedFunctionPointerAttribute).GetConstructor(new[] { typeof(CallingConvention) })!;
            type.SetCustomAttribute(new CustomAttributeBuilder(attributeConstructor, new object[] { CallingConvention.Winapi }));

            ConstructorBuilder constructor = type.DefineConstructor(
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.RTSpecialName,
                CallingConventions.Standard,
                new[] { typeof(object), typeof(IntPtr) });
            constructor.SetImplementationFlags(MethodImplAttributes.Runtime | MethodImplAttributes.Managed);

            MethodBuilder invoke = type.DefineMethod("Invoke",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.NewSlot | MethodAttributes.Virtual,
                returnType,
                parameterTypes);
            invoke.SetImplementationFlags(MethodImplAttributes.Runtime | MethodImplAttributes.Managed);
            return type.CreateType()!;
        }
    }

    private static NativeType ResolveType(string typeName, bool isReturn)
    {
        string normalized = typeName.Trim().ToLowerInvariant();
        return normalized switch
        {
            "void" when isReturn => new NativeType(typeof(void)),
            "bool" => new NativeType(typeof(int), IsBoolean: true),
            "string" when !isReturn => new NativeType(typeof(IntPtr), IsWideString: true),
            "wstring" when isReturn => new NativeType(typeof(IntPtr), IsWideString: true),
            "pointer" or "ptr" or "intptr" or "handle" => new NativeType(typeof(IntPtr)),
            "sbyte" or "int8" => new NativeType(typeof(sbyte)),
            "byte" or "uint8" => new NativeType(typeof(byte)),
            "short" or "int16" => new NativeType(typeof(short)),
            "ushort" or "uint16" => new NativeType(typeof(ushort)),
            "int" or "int32" => new NativeType(typeof(int)),
            "uint" or "uint32" => new NativeType(typeof(uint)),
            "int64" or "long" => new NativeType(typeof(long)),
            "uint64" or "ulong" => new NativeType(typeof(ulong)),
            "float" or "single" => new NativeType(typeof(float)),
            "double" => new NativeType(typeof(double)),
            _ => throw new ArgumentException($"不支持的原生 API 类型“{typeName}”。支持：void、bool、byte、sbyte、short、ushort、int、uint、int64、uint64、float、double、pointer、string（UTF-16 参数）和 wstring（UTF-16 返回值）。", nameof(typeName)),
        };
    }

    private static IntPtr ToPointer(object? value) => value switch
    {
        null => IntPtr.Zero,
        IntPtr pointer => pointer,
        UIntPtr pointer => new IntPtr(unchecked((long)pointer.ToUInt64())),
        _ => new IntPtr(Convert.ToInt64(value, CultureInfo.InvariantCulture)),
    };

    private sealed record NativeType(Type ClrType, bool IsBoolean = false, bool IsWideString = false);
}
