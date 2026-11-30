using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace Shouwang;

/// <summary>
/// 极简条件表达式（作用于 flags）：
///   原子 := flag | !flag | 键 比较符 数字
///   连接 := 且 / 或（且优先）
/// 不支持括号嵌套。
/// </summary>
public static class FlagCondition
{
    public static bool Evaluate(string expr, Flags flags)
    {
        if (string.IsNullOrWhiteSpace(expr)) return true;

        foreach (string orPart in expr.Split("或", StringSplitOptions.RemoveEmptyEntries))
        {
            bool all = true;
            string[] atoms = orPart.Split("且", StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in atoms)
            {
                if (!Atom(raw.Trim(), flags))
                {
                    all = false;
                    break;
                }
            }
            if (all && atoms.Length > 0) return true;
        }
        return false;
    }

    private static bool Atom(string atom, Flags flags)
    {
        if (atom.Length == 0) return true;

        if (atom[0] == '!') return !flags.GetBool(atom[1..].Trim());

        foreach (string op in new[] { ">=", "<=", "==", "!=", ">", "<" })
        {
            int pos = atom.IndexOf(op, StringComparison.Ordinal);
            if (pos <= 0) continue;
            string key = atom[..pos].Trim();
            if (!int.TryParse(atom[(pos + op.Length)..].Trim(), out int value)) return false;
            int actual = flags.Numeric(key);
            return op switch
            {
                ">=" => actual >= value,
                "<=" => actual <= value,
                "==" => actual == value,
                "!=" => actual != value,
                ">" => actual > value,
                "<" => actual < value,
                _ => false,
            };
        }

        return flags.GetBool(atom);
    }

    /// <summary>文本变量插值：{key} 取 flags，缺失回退为空串。</summary>
    public static string Interpolate(string text, Flags flags)
    {
        if (text == null || !text.Contains('{')) return text ?? "";
        var sb = new StringBuilder();
        int i = 0;
        while (i < text.Length)
        {
            int open = text.IndexOf('{', i);
            if (open < 0)
            {
                sb.Append(text, i, text.Length - i);
                break;
            }
            int close = text.IndexOf('}', open + 1);
            if (close < 0)
            {
                sb.Append(text, i, text.Length - i);
                break;
            }
            sb.Append(text, i, open - i);
            string key = text[(open + 1)..close].Trim();
            sb.Append(flags.Has(key) ? flags.GetString(key).Length > 0
                ? flags.GetString(key)
                : flags.Numeric(key).ToString() : "");
            i = close + 1;
        }
        return sb.ToString();
    }
}
