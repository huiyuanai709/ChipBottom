using System.Globalization;
using Avalonia.Data.Converters;

namespace ChipBottom.App.Converters;

public sealed class IntEqualsConverter : IValueConverter
{
    public int To { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int number && number == To;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
