using System.Globalization;
using System.Text;

namespace XTerminal.Spikes.S07.Logger;

/// <summary>
/// A tiny JSON object writer, so the logger has no dependency beyond Microsoft.Build.Framework (System.Text.Json
/// isn't part of netstandard2.0, and a second copy could clash with MSBuild's own).
/// </summary>
internal sealed class Json
{
    private readonly StringBuilder _builder = new StringBuilder("{");
    private bool _first = true;

    public Json Add(string name, string value)
    {
        Name(name);
        if (value == null)
        {
            _builder.Append("null");
        }
        else
        {
            String(value);
        }

        return this;
    }

    public Json Add(string name, long value)
    {
        Name(name);
        _builder.Append(value.ToString(CultureInfo.InvariantCulture));
        return this;
    }

    public Json Add(string name, bool value)
    {
        Name(name);
        _builder.Append(value ? "true" : "false");
        return this;
    }

    public Json Add(string name, IEnumerable<string> values)
    {
        Name(name);
        _builder.Append('[');
        var first = true;
        foreach (var value in values)
        {
            if (!first)
            {
                _builder.Append(',');
            }

            first = false;
            String(value);
        }

        _builder.Append(']');
        return this;
    }

    /// <summary>Adds an object whose members are already JSON text.</summary>
    public Json AddRaw(string name, string json)
    {
        Name(name);
        _builder.Append(json);
        return this;
    }

    public override string ToString() => _builder.ToString() + "}";

    private void Name(string name)
    {
        if (!_first)
        {
            _builder.Append(',');
        }

        _first = false;
        String(name);
        _builder.Append(':');
    }

    private void String(string value)
    {
        _builder.Append('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"': _builder.Append("\\\""); break;
                case '\\': _builder.Append("\\\\"); break;
                case '\n': _builder.Append("\\n"); break;
                case '\r': _builder.Append("\\r"); break;
                case '\t': _builder.Append("\\t"); break;
                default:
                    if (c < ' ')
                    {
                        _builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        _builder.Append(c);
                    }

                    break;
            }
        }

        _builder.Append('"');
    }
}
