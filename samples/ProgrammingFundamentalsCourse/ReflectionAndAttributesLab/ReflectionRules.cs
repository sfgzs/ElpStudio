#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ReflectionAndAttributesLab;

[AttributeUsage(AttributeTargets.Property)]
public sealed class RequiredFieldAttribute : Attribute
{
    public RequiredFieldAttribute(string message = "必填字段不能为空") => Message = message;
    public string Message { get; }
}

[AttributeUsage(AttributeTargets.Class)]
public sealed class ValidatorPluginAttribute : Attribute { }

public sealed class DeviceRecord
{
    [RequiredField("设备编号不能为空")]
    public string DeviceId { get; set; } = "";

    [RequiredField]
    public string Description { get; set; } = "";

    public int Priority { get; set; }
}

[ValidatorPlugin]
public sealed class DeviceValidator { }

public static class ReflectionRules
{
    /// <summary>读取属性上的 RequiredField 特性并校验，返回可读错误列表。</summary>
    public static List<string> Validate(object instance)
    {
        if (instance is null) throw new ArgumentNullException(nameof(instance));
        var errors = new List<string>();
        foreach (PropertyInfo property in instance.GetType().GetProperties())
        {
            RequiredFieldAttribute? attribute = property.GetCustomAttribute<RequiredFieldAttribute>();
            if (attribute is null) continue;
            object? value = property.GetValue(instance);
            if (value is null || (value is string text && string.IsNullOrWhiteSpace(text)))
                errors.Add(property.Name + "：" + attribute.Message);
        }
        return errors;
    }

    /// <summary>扫描程序集中带 ValidatorPlugin 标记的类型：最小「插件发现」模型。</summary>
    public static List<string> DiscoverValidatorTypes(Assembly assembly)
    {
        if (assembly is null) throw new ArgumentNullException(nameof(assembly));
        return assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<ValidatorPluginAttribute>() is not null)
            .Select(t => t.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
    }

    public static string Describe(Type type)
        => type.Name + "，公开属性 " + type.GetProperties().Length + " 个";
}
