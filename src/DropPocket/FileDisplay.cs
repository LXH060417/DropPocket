using DropPocket.Core;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media;

namespace DropPocket;

internal sealed class FileDisplay : IValueConverter
{
    internal static string Reason(Problem kind) => kind switch
    {
        Problem.Missing => "原路径找不到文件",
        Problem.Directory => "不支持磁盘根目录或类型不匹配",
        Problem.Network => "暂不支持网络位置，请先保存到本机",
        Problem.Cloud => "云端占位文件，请先另存到本机",
        Problem.Link => "暂不支持符号链接或云端重解析点",
        Problem.Unavailable => "无法访问，请检查权限或磁盘",
        Problem.Duplicate => "该路径已在口袋中",
        Problem.Incomplete => "目录内有不可用的项目",
        Problem.ChangedKind => "原路径类型已变",
        Problem.Invalid => "不是有效的本地文件路径",
        _ => "请选择本地文件"
    };

    private static (Brush Ink, Brush Background) Pair(string ink, string background)
    {
        Brush color = (Brush)new BrushConverter().ConvertFromString(ink)!;
        Brush tint = (Brush)new BrushConverter().ConvertFromString(background)!;
        color.Freeze();
        tint.Freeze();
        return (color, tint);
    }

    private static readonly (Brush Ink, Brush Background) Blue = Pair("#2352B0", "#D9E7FF");
    private static readonly (Brush Ink, Brush Background) Coral = Pair("#B03C34", "#FFE1DC");
    private static readonly (Brush Ink, Brush Background) Violet = Pair("#694ABB", "#E9E0FF");
    private static readonly (Brush Ink, Brush Background) Green = Pair("#177250", "#D4F3E6");
    private static readonly (Brush Ink, Brush Background) Gold = Pair("#89520F", "#FFEBC5");
    private static readonly (Brush Ink, Brush Background) Gray = Pair("#425878", "#E0E7F2");

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (parameter is "reason" && value is Problem p) return Reason(p);
        if (value is not string source) return "";
        if (parameter is "folder") return Compact(source);
        string ext = Path.GetExtension(source).TrimStart('.').ToUpperInvariant();
        var pair = ext switch
        {
            "PNG" or "JPG" or "GIF" or "JPEG" or "WEBP" or "SVG" or "BMP" or "PSD" or "HEIC" => Violet,
            "PDF" or "PPTX" or "PPT" => Coral,
            "DOC" or "DOCX" or "ODT" or "MD" or "RTF" => Blue,
            "XLS" or "XLSX" or "CSV" or "ODS" or "JSON" => Green,
            "RAR" or "7Z" or "ZIP" or "TAR" or "GZ" or "MP4" or "MOV" or "MP3" => Gold,
            _ => Gray
        };
        if (parameter is "color") return pair.Ink;
        if (parameter is "tint") return pair.Background;
        return ext switch
        {
            "JPEG" => "JPG",
            "DOCX" => "DOC",
            "XLSX" => "XLS",
            "PPTX" => "PPT",
            _ when ext.Length is >= 1 and <= 3 && ext.All(char.IsAsciiLetterOrDigit) => ext,
            _ => "FILE"
        };
    }

    internal static string Compact(string path)
    {
        if (path.Length <= 26) return path;
        var leaf = Path.GetFileName(path);
        var parent = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(parent) || leaf.Length == 0) return path;
        return $@"{path[..2]}\…\{Path.GetFileName(parent)}\{leaf}";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
