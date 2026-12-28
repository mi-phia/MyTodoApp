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
        // サイドバーの【開閉ボタン】がクリックされたときの処理
        private void SidebarToggleButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 現在の状態から変更後の状態を決める
            bool collapse = !_isSidebarCollapsed;

            // 変更後の幅
            double targetWidth = collapse ? 64 : 250;

            // サイドバーを開く場合
            if (!collapse)
            {
                // コンパクトメニューを隠す
                SidebarCompactPanel.Visibility =
                    Visibility.Collapsed;

                // 通常の内容を表示
                SidebarContent.Visibility =
                    Visibility.Visible;

                SidebarToggleButton.Content = "◀";

                // ロゴを表示
                LogoImage.Visibility =
                    Visibility.Visible;
            }

            // アニメーションを作成
            DoubleAnimation animation = new DoubleAnimation
            {
                From = SidebarPanel.ActualWidth,

                To = targetWidth,

                Duration = new Duration(
                    TimeSpan.FromMilliseconds(60))
            };

            // アニメーション終了後
            animation.Completed += (_, _) =>
            {
                // アニメーションを解除
                SidebarPanel.BeginAnimation(
                    FrameworkElement.WidthProperty,
                    null);

                // 最終的な幅を設定
                SidebarPanel.Width = targetWidth;

                // 状態を更新
                _isSidebarCollapsed = collapse;

                if (collapse)
                {
                    // 通常メニューを隠す
                    SidebarContent.Visibility =
                        Visibility.Collapsed;

                    // アイコンメニューを表示
                    SidebarCompactPanel.Visibility =
                        Visibility.Visible;

                    SidebarToggleButton.Content = "▶";

                    // ロゴを表示
                    LogoImage.Visibility =
                        Visibility.Collapsed;
                }
                else
                {
                    // 通常メニューを表示
                    SidebarContent.Visibility =
                        Visibility.Visible;

                    // アイコンメニューを隠す
                    SidebarCompactPanel.Visibility =
                        Visibility.Collapsed;

                    SidebarToggleButton.Content = "◀";

                    // ロゴを表示
                    LogoImage.Visibility =
                        Visibility.Visible;
                }
            };

            // アニメーション開始
            SidebarPanel.BeginAnimation(
                FrameworkElement.WidthProperty,
                animation);
        }

        // サイドバーの状態を即時反映する
        private void ApplySidebarState(bool collapsed)
        {
            // アニメーションを解除
            SidebarPanel.BeginAnimation(
                FrameworkElement.WidthProperty,
                null);

            // 状態を保存
            _isSidebarCollapsed = collapsed;

            // サイドバーの幅を設定
            SidebarPanel.Width = collapsed ? 64 : 250;

            // 通常メニューとアイコンメニューを切り替える
            SidebarContent.Visibility = collapsed
                ? Visibility.Collapsed
                : Visibility.Visible;

            SidebarCompactPanel.Visibility = collapsed
                ? Visibility.Visible
                : Visibility.Collapsed;

            // 開閉ボタンの表示を変更
            SidebarToggleButton.Content = collapsed
                ? "▶"
                : "◀";

            // ロゴを表示
            LogoImage.Visibility = collapsed
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        // 【コンパクトメニュー】がクリックされたときの処理
        private void SidebarCompactMenuButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // クリックされたボタンを取得
            if (sender is not Button button)
            {
                return;
            }

            // サイドバーを開く
            SidebarToggleButton_Click(sender, e);

            switch (button.Tag as string)
            {
                case "Search":

                    // 検索欄にフォーカス
                    SidebarSearchTextBox.Focus();

                    break;

                case "Tags":

                    // タグ管理を展開する
                    TagManagementExpander.IsExpanded = true;

                    // タグ管理が見える位置まで移動
                    TagManagementExpander.BringIntoView();

                    break;

                case "Lists":

                    // リスト一覧を展開する
                    TodoListExpander.IsExpanded = true;

                    // リスト一覧が見える位置まで移動
                    TodoListExpander.BringIntoView();

                    break;

                case "Backup":

                    // バックアップを展開する
                    BackupExpander.IsExpanded = true;

                    // リスト一覧が見える位置まで移動
                    BackupExpander.BringIntoView();

                    break;
            }
        }
    }
}
