using Microsoft.Win32;
using MyTodoApp;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MyTodoApp.Wpf
{
    public partial class MainWindow
    {
        // ウィンドウを閉じるときの処理
        private void Window_Closing(
            object? sender,
            System.ComponentModel.CancelEventArgs e)
        {
            // 直前のウィンドウ設定を保存
            SaveWindowSettings();
        }

        // ウィンドウ設定を保存する処理
        private void SaveWindowSettings()
        {
            try
            {
                // 保存先のフォルダを作成
                Directory.CreateDirectory(
                    System.IO.Path.GetDirectoryName(_windowSettingsPath)!);

                // 通常サイズのウィンドウ情報を取得
                Rect bounds = WindowState == WindowState.Normal
                    ? new Rect(Left, Top, Width, Height)
                    : RestoreBounds;

                // 保存する設定を作成
                var settings = new WindowSettings
                {
                    Width = bounds.Width > 0 ? bounds.Width : Width,
                    Height = bounds.Height > 0 ? bounds.Height : Height,

                    Left = bounds.Left,
                    Top = bounds.Top,

                    IsMaximized = WindowState == WindowState.Maximized,

                    IsSidebarCollapsed = _isSidebarCollapsed
                };

                // JSONに変換
                string json = JsonSerializer.Serialize(
                    settings,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });

                // ファイルに保存
                File.WriteAllText(_windowSettingsPath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"ウィンドウ設定の保存に失敗しました: {ex.Message}");
            }
        }

        // ウィンドウ設定を読み込む処理
        private void LoadWindowSettings()
        {
            // 保存ファイルが存在しない場合は何もしない
            if (!File.Exists(_windowSettingsPath))
            {
                return;
            }

            try
            {
                // 保存ファイルを読み込む
                string json = File.ReadAllText(_windowSettingsPath);

                // JSONをオブジェクトに変換
                WindowSettings? settings =
                    JsonSerializer.Deserialize<WindowSettings>(json);

                if (settings == null)
                {
                    return;
                }

                // 画面からはみ出さないようにサイズを調整
                double maxWidth =
                    Math.Max(MinWidth, SystemParameters.WorkArea.Width);

                double maxHeight =
                    Math.Max(MinHeight, SystemParameters.WorkArea.Height);

                // 幅を復元
                if (double.IsFinite(settings.Width) &&
                    settings.Width >= MinWidth)
                {
                    Width = Math.Clamp(
                        settings.Width,
                        MinWidth,
                        maxWidth);
                }

                // 高さを復元
                if (double.IsFinite(settings.Height) &&
                    settings.Height >= MinHeight)
                {
                    Height = Math.Clamp(
                        settings.Height,
                        MinHeight,
                        maxHeight);
                }

                // ウィンドウの位置を復元
                if (settings.Left.HasValue &&
                    settings.Top.HasValue &&
                    double.IsFinite(settings.Left.Value) &&
                    double.IsFinite(settings.Top.Value))
                {
                    // デスクトップの範囲を取得
                    double virtualLeft = SystemParameters.VirtualScreenLeft;
                    double virtualTop = SystemParameters.VirtualScreenTop;

                    double virtualRight =
                        virtualLeft + SystemParameters.VirtualScreenWidth;

                    double virtualBottom =
                        virtualTop + SystemParameters.VirtualScreenHeight;

                    // 画面からはみ出さない位置に調整
                    double maxLeft = Math.Max(
                        virtualLeft,
                        virtualRight - Width);

                    double maxTop = Math.Max(
                        virtualTop,
                        virtualBottom - Height);

                    Left = Math.Clamp(
                        settings.Left.Value,
                        virtualLeft,
                        maxLeft);

                    Top = Math.Clamp(
                        settings.Top.Value,
                        virtualTop,
                        maxTop);

                    // 保存した位置を優先する
                    WindowStartupLocation = WindowStartupLocation.Manual;
                }

                // 最大化状態を復元
                if (settings.IsMaximized)
                {
                    WindowState = WindowState.Maximized;
                }

                // サイドバーの状態を復元
                ApplySidebarState(settings.IsSidebarCollapsed);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"ウィンドウ設定の読み込みに失敗しました: {ex.Message}");
            }
        }

        // ウィンドウ設定を保存するためのクラス
        private sealed class WindowSettings
        {
            // ウィンドウの大きさ
            public double Width { get; set; }

            public double Height { get; set; }

            // ウィンドウの表示位置
            public double? Left { get; set; }

            public double? Top { get; set; }

            public bool IsMaximized { get; set; }

            // サイドバーの折りたたみ状態
            public bool IsSidebarCollapsed { get; set; }
        }

    }
}
