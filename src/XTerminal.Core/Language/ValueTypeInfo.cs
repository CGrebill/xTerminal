using System.Collections.Concurrent;
using System.Reflection;
using XTerminal.Extensibility;

namespace XTerminal.Core.Language;

/// <summary>Calls a value type's static members (<see cref="IValueType{TSelf}"/>) without knowing the type at compile time.</summary>
internal abstract class ValueTypeInfo
{
    private static readonly ConcurrentDictionary<Type, ValueTypeInfo?> Cache = new();

    private static readonly MethodInfo CreateMethod =
        typeof(ValueTypeInfo).GetMethod(nameof(Create), BindingFlags.NonPublic | BindingFlags.Static)!;

    public abstract Type Type { get; }

    public abstract string Name { get; }

    public abstract ValueShape Shape { get; }

    public abstract object? Parse(ValueToken token);

    public abstract string Format(object value);

    /// <summary>The info for a value type, a plain <see cref="string"/> (read as text), or null.</summary>
    public static ValueTypeInfo? For(Type type) => Cache.GetOrAdd(type, static t =>
    {
        if (t == typeof(string))
        {
            return new StringInfo();
        }

        bool implements = t.GetInterfaces().Any(i =>
            i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValueType<>) && i.GenericTypeArguments[0] == t);
        return implements ? (ValueTypeInfo)CreateMethod.MakeGenericMethod(t).Invoke(null, null)! : null;
    });

    private static ValueTypeInfo<T> Create<T>()
        where T : class, IValueType<T> => new();

    /// <summary>A plain string option (<c>Configuration</c>): any token but a block reference.</summary>
    private sealed class StringInfo : ValueTypeInfo
    {
        public override Type Type => typeof(string);

        public override string Name => "Text";

        public override ValueShape Shape => ValueShape.Word;

        public override object? Parse(ValueToken token) => token.Text.Length > 0 && (token.Quoted || !token.Text.StartsWith('#')) ? token.Text : null;

        public override string Format(object value) => (string)value;
    }
}

internal sealed class ValueTypeInfo<T> : ValueTypeInfo
    where T : class, IValueType<T>
{
    public override Type Type => typeof(T);

    public override string Name => T.Name;

    public override ValueShape Shape => T.Shape;

    public override object? Parse(ValueToken token) => T.Parse(token);

    public override string Format(object value) => ((T)value).Format();
}
