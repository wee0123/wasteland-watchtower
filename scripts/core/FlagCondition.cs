using System;
using System.Collections.Generic;
using System.Text;

namespace Shouwang;

/// <summary>
/// 极简条件表达式（作用于 flags 与背包）：
///   原子 := flag | !flag | 键 比较符 数字 | item.物品id | item.物品id 比较符 数字
///   连接 := 且 / 或（且优先）
/// 不支持括号嵌套。
/// </summary>
public static class FlagCondition
{
    public static bool Evaluate(string expr, Flags flags, Inventory? inv = null)
    {
        if (string.IsNullOrWhiteSpace(expr)) return true;

        foreach (string orPart in expr.Split("或", StringSplitOptions.RemoveEmptyEntries))
        {
            bool all = true;
            string[] atoms = orPart.Split("且", StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in atoms)
            {
                if (!Atom(raw.Trim(), flags, inv))
                {
                    all = false;
                    break;
                }
            }
            if (all && atoms.Length > 0) return true;
        }
        return false;
    }

    private static bool Atom(string atom, Flags flags, Inventory? inv)
    {
        if (atom.Length == 0) return true;

        bool negate = false;
        if (atom[0] == '!')
        {
            negate = true;
            atom = atom[1..].Trim();
        }

        int result;
        if (!EvaluateRaw(atom, flags, inv, out result)) return false;
        bool truth = result != 0;
        return negate ? !truth : truth;
    }

    private static bool EvaluateRaw(string atom, Flags flags, Inventory? inv, out int result)
    {
        result = 0;

        foreach (string op in new[] { ">=", "<=", "==", "!=", ">", "<" })
        {
            int pos = atom.IndexOf(op, StringComparison.Ordinal);
            if (pos <= 0) continue;
            string key = atom[..pos].Trim();
            if (!int.TryParse(atom[(pos + op.Length)..].Trim(), out int value)) return false;
            int actual = Numeric(key, flags, inv);
            result = op switch
            {
                ">=" => actual >= value ? 1 : 0,
                "<=" => actual <= value ? 1 : 0,
                "==" => actual == value ? 1 : 0,
                "!=" => actual != value ? 1 : 0,
                ">" => actual > value ? 1 : 0,
                "<" => actual < value ? 1 : 0,
                _ => 0,
            };
            return true;
        }

        result = Numeric(atom, flags, inv);
        return true;
    }

    private static int Numeric(string key, Flags flags, Inventory? inv)
    {
        if (key.StartsWith("item.", StringComparison.Ordinal))
            return inv?.Get(key[5..].Trim()) ?? 0;
        return flags.Numeric(key);
    }

    /// <summary>
    /// 条件不满足时，列出「缺什么物品、缺几个」。用于把选项置灰并提示（策划第 9 条）。
    /// 只处理 item.xxx >= n 这一种写法，其余条件无法具名就返回空。
    /// </summary>
    public static List<string> MissingItems(string expr, Flags flags, Inventory? inv)
    {
        var res = new List<string>();
        if (string.IsNullOrWhiteSpace(expr)) return res;

        foreach (string atom in expr.Split(new[] { "且", "或" }, StringSplitOptions.RemoveEmptyEntries))
        {
            string a = atom.Trim();
            int pos = a.IndexOf(">=", StringComparison.Ordinal);
            if (pos <= 0) continue;

            string key = a[..pos].Trim();
            if (!key.StartsWith("item.", StringComparison.Ordinal)) continue;
            if (!int.TryParse(a[(pos + 2)..].Trim(), out int need)) continue;

            string id = key[5..].Trim();
            int have = inv?.Get(id) ?? 0;
            if (have >= need) continue;

            string name = ItemDb.Get(id)?.Name ?? id;
            res.Add($"{name} ×{need - have}");
        }
        return res;
    }

    /// <summary>文本变量插值：{key} 取 flags，{item.xxx} 取背包数量，缺失回退为空串。</summary>
    public static string Interpolate(string text, Flags flags, Inventory? inv = null)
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

            if (key.StartsWith("item.", StringComparison.Ordinal))
            {
                sb.Append(inv?.Get(key[5..].Trim()) ?? 0);
            }
            else if (flags.Has(key))
            {
                string s = flags.GetString(key);
                sb.Append(s.Length > 0 ? s : flags.Numeric(key).ToString());
            }
            i = close + 1;
        }
        return sb.ToString();
    }
}
