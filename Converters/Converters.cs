using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using FluFlowMedia.Models;
using Windows.UI;

namespace FluFlowMedia.Converters;

public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is Visibility v && v == Visibility.Visible;
}

public class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is Visibility.Visible ? false : true;
}

public class AccentColorToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var color = value switch
        {
            "System" => Colors.DodgerBlue, "#FF0000" => Colors.Red,
            "#0000FF" => Colors.Blue, "#008000" => Colors.Green,
            "#800080" => Colors.Purple, _ => Colors.DodgerBlue
        };
        return new SolidColorBrush(color);
    }
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

public class MaterialToIndexConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is BackgroundMaterial m ? (int)m : 0;
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is int i ? (BackgroundMaterial)i : BackgroundMaterial.Mica;
}

public class ThemeToIndexConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is AppThemeMode t ? (int)t : 0;
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is int i ? (AppThemeMode)i : AppThemeMode.System;
}

public class AccentToIndexConverter : IValueConverter
{
    private static readonly List<string> C = ["System", "#FF0000", "#0000FF", "#008000", "#800080"];
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is string s ? C.IndexOf(s) : 0;
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is int i && i >= 0 && i < C.Count ? C[i] : "System";
}

public class NavDisplayModeToIndexConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is NavigationDisplayMode m ? (int)m : 0;
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is int i ? (NavigationDisplayMode)i : NavigationDisplayMode.Expanded;
}

public class NodeCategoryToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var color = value is NodeCategory c ? c switch
        {
            NodeCategory.Input => Color.FromArgb(255, 76, 175, 80),
            NodeCategory.Processing => Color.FromArgb(255, 33, 150, 243),
            NodeCategory.Output => Color.FromArgb(255, 156, 39, 176),
            NodeCategory.Published => Color.FromArgb(255, 255, 152, 0),
            NodeCategory.Custom => Color.FromArgb(255, 0, 150, 136),
            NodeCategory.ExternalInterface => Color.FromArgb(255, 96, 125, 139),
            _ => Colors.Gray
        } : Colors.Gray;
        return color;
    }
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

public class PortDataTypeToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var color = value is PortDataType d ? d switch
        {
            PortDataType.Video => Color.FromArgb(255, 233, 30, 99),
            PortDataType.Audio => Color.FromArgb(255, 0, 188, 212),
            PortDataType.Subtitle => Color.FromArgb(255, 255, 152, 0),
            PortDataType.File => Color.FromArgb(255, 139, 195, 74),
            _ => Colors.Gray
        } : Colors.Gray;
        return color;
    }
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

public class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value != null ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

public class EmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is int count && count == 0) return Visibility.Visible;
        return Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

public class FfmpegStatusGlyphConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? "" : "";
    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}
