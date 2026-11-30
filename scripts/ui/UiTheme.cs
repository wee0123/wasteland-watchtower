using Godot;

namespace Shouwang;

public static class UiTheme
{
    /// <summary>全局主题：中文用系统字体，避免 Godot 默认字体缺 CJK 字形。</summary>
    public static Theme Create()
    {
        var font = new SystemFont
        {
            FontNames = new[]
            {
                "Microsoft YaHei", "Noto Sans CJK SC", "SimHei", "PingFang SC",
            },
        };
        return new Theme { DefaultFont = font, DefaultFontSize = 24 };
    }

    public static StyleBoxFlat Panel(Color bg, Color border, int radius = 6)
    {
        var style = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(radius);
        style.SetContentMarginAll(20);
        return style;
    }
}
