using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace MyTodoApp.Wpf
{
    public class TagColorToBrushConverter : IValueConverter
    {
        // 文字列をBrushに変換
        public object Convert(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture)
        {
            if (value is string color)
            {
                try
                {
                    var brushConverter = new BrushConverter();

                    var brush = brushConverter.ConvertFromString(color)
                        as Brush;

                    return brush ?? Brushes.LightBlue;
                }
                catch
                {
                    return Brushes.LightBlue;
                }
            }

            return Brushes.LightBlue;
        }

        // 今回は逆変換しない
        public object ConvertBack(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }
}