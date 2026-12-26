using System;
using System.Text;

namespace GenJson.Generator;

internal sealed class IndentedCodeWriter
{
    private static readonly string[] IndentCache =
    {
        "",
        "    ",
        "        ",
        "            ",
        "                ",
        "                    ",
        "                        ",
        "                            ",
        "                                ",
        "                                    ",
        "                                        "
    };

    private readonly StringBuilder _sb;
    private int _indentLevel;
    private bool _atLineStart = true;

    public IndentedCodeWriter()
    {
        _sb = new StringBuilder();
    }

    public IndentedCodeWriter(int capacity)
    {
        _sb = new StringBuilder(capacity);
    }

    public int IndentLevel => _indentLevel;

    public void Indent()
    {
        _indentLevel++;
    }

    public void Unindent()
    {
        if (_indentLevel == 0)
        {
            throw new InvalidOperationException("Cannot unindent below level 0.");
        }

        _indentLevel--;
    }

    public void BeginBlock()
    {
        AppendLine("{");
        Indent();
    }

    public void EndBlock(string suffix = "")
    {
        Unindent();
        if (suffix.Length == 0)
        {
            AppendLine("}");
        }
        else
        {
            AppendIndentIfNeeded();
            _sb.Append('}');
            _sb.AppendLine(suffix);
            _atLineStart = true;
        }
    }

    public void Append(char value)
    {
        AppendIndentIfNeeded();
        _sb.Append(value);
        _atLineStart = false;
    }

    public void Append(int value)
    {
        AppendIndentIfNeeded();
        _sb.Append(value);
        _atLineStart = false;
    }

    public void Append(string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        AppendIndentIfNeeded();
        _sb.Append(text);
        _atLineStart = false;
    }

    public void AppendLine()
    {
        _sb.AppendLine();
        _atLineStart = true;
    }

    public void AppendLine(string text)
    {
        AppendIndentIfNeeded();
        _sb.AppendLine(text);
        _atLineStart = true;
    }

    public override string ToString()
    {
        return _sb.ToString();
    }

    private void AppendIndentIfNeeded()
    {
        if (!_atLineStart)
        {
            return;
        }

        if (_indentLevel < IndentCache.Length)
        {
            _sb.Append(IndentCache[_indentLevel]);
        }
        else
        {
            _sb.Append(' ', _indentLevel * 4);
        }

        _atLineStart = false;
    }
}
