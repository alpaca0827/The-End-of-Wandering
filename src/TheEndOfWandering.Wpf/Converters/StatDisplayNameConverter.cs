using System.Globalization;
using System.Windows.Data;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Wpf.Converters;

public sealed class StatDisplayNameConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        EchoStatCatalogRules.Format(value?.ToString());

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
