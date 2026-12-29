using DropPocket.Core;
using System.Globalization;
using System.IO;
using System.Windows.Data;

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

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (parameter is "reason" && value is Problem p) return Reason(p);
        return parameter is "folder" && value is string path ? Compact(path) : "";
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
