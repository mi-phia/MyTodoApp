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
        // 時刻選択機能の初期化
        private void InitializeDueTimePicker()
        {
            // 0～23時を登録
            for (int hour = 0; hour < 24; hour++)
            {
                DueHourListBox.Items.Add(hour.ToString("00"));
            }

            // 00～59分を登録
            for (int minute = 0; minute < 60; minute++)
            {
                DueMinuteListBox.Items.Add(minute.ToString("00"));
            }

            // 時計ボタンを押したとき
            OpenDueTimePickerButton.Click +=
                OpenDueTimePickerButton_Click;

            // 決定ボタンを押したとき
            ApplyDueTimeButton.Click +=
                ApplyDueTimeButton_Click;

            // クリアボタンを押したとき
            ClearDueTimeButton.Click +=
                ClearDueTimeButton_Click;

            // ポップアップが開いたとき
            DueTimePickerPopup.Opened += DueTimePickerPopup_Opened;
        }

        // 【時計ボタン】がクリックされた時の処理
        private void OpenDueTimePickerButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 最初に選択状態を解除する
            DueHourListBox.SelectedIndex = -1;
            DueMinuteListBox.SelectedIndex = -1;

            // 現在入力されている時刻を取得する
            string currentTime = DueTimeTextBox.Text.Trim();

            // 入力済みの時刻が正しい形式なら、一覧に反映する
            if (TimeOnly.TryParseExact(
                currentTime,
                "HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out TimeOnly selectedTime))
            {
                DueHourListBox.SelectedIndex = selectedTime.Hour;
                DueMinuteListBox.SelectedIndex = selectedTime.Minute;
            }

            // 時刻選択画面を開く
            DueTimePickerPopup.IsOpen = true;
        }


        // 選択されている項目を中央にスクロールする
        private void DueTimePickerPopup_Opened(
            object? sender,
            EventArgs e)
        {
            // 時と分をそれぞれ中央付近に表示する
            ScrollSelectedItemToCenter(DueHourListBox);
            ScrollSelectedItemToCenter(DueMinuteListBox);
        }

        // 選択されている項目を中央にスクロールするための処理
        private void ScrollSelectedItemToCenter(ListBox listBox)
        {
            // 選択されていない場合
            if (listBox.SelectedItem == null)
            {
                // 一覧の先頭を表示する
                if (listBox.Items.Count > 0)
                {
                    listBox.ScrollIntoView(listBox.Items[0]);
                }

                return;
            }

            // 選択項目を表示範囲に入れる
            listBox.ScrollIntoView(listBox.SelectedItem);

            // 表示位置を更新する
            listBox.UpdateLayout();

            // ListBox内のScrollViewerを取得する
            ScrollViewer? scrollViewer =
                FindVisualChild<ScrollViewer>(listBox);

            // 選択項目の表示部品を取得する
            FrameworkElement? itemContainer =
                listBox.ItemContainerGenerator
                .ContainerFromItem(listBox.SelectedItem)
                as FrameworkElement;

            // 必要な部品が取得できなければ終了
            if (scrollViewer == null || itemContainer == null)
            {
                return;
            }

            // 選択項目の現在位置を取得する
            Point itemPosition =
                itemContainer.TranslatePoint(
                    new Point(0, 0),
                    scrollViewer);

            // 選択項目を中央に置くためのスクロール量を計算する
            double targetOffset =
                scrollViewer.VerticalOffset
                + itemPosition.Y
                + itemContainer.ActualHeight / 2
                - scrollViewer.ViewportHeight / 2;

            // スクロール量がマイナスにならないようにする
            if (targetOffset < 0)
            {
                targetOffset = 0;
            }

            // 計算した位置までスクロールする
            scrollViewer.ScrollToVerticalOffset(targetOffset);
        }

        // VisualTreeの中から指定した部品を探す
        private T? FindVisualChild<T>(DependencyObject parent)
            where T : DependencyObject
        {
            // 子要素の数を取得する
            int childCount = VisualTreeHelper.GetChildrenCount(parent);

            // すべての子要素を調べる
            for (int i = 0; i < childCount; i++)
            {
                DependencyObject child =
                    VisualTreeHelper.GetChild(parent, i);

                // 探している部品が見つかった場合
                if (child is T target)
                {
                    return target;
                }

                // 子要素の中も再帰的に調べる
                T? result = FindVisualChild<T>(child);

                if (result != null)
                {
                    return result;
                }
            }

            // 見つからなかった場合
            return null;
        }


        // 時計ポップアップの【決定ボタン】がクリックされた時の処理
        private void ApplyDueTimeButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 時と分が両方選択されているか確認
            if (DueHourListBox.SelectedIndex < 0 ||
                DueMinuteListBox.SelectedIndex < 0)
            {
                MessageBox.Show(
                    "時と分の両方を選択してください。",
                    "時刻の選択",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            // 選択した時刻を入力欄に反映
            DueTimeTextBox.Text =
                $"{DueHourListBox.SelectedIndex:00}:" +
                $"{DueMinuteListBox.SelectedIndex:00}";

            // ポップアップを閉じる
            DueTimePickerPopup.IsOpen = false;
        }

        // 時計ポップアップの【クリアボタン】がクリックされた時の処理
        private void ClearDueTimeButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 入力欄を空にする
            DueTimeTextBox.Clear();

            // 選択状態を解除
            DueHourListBox.SelectedIndex = -1;
            DueMinuteListBox.SelectedIndex = -1;

            // ポップアップを閉じる
            DueTimePickerPopup.IsOpen = false;
        }


        // 期限切れ状態を定期的に更新
        private void OverdueTimer_Tick(
            object? sender,
            EventArgs e)
        {
            // すべてのタスクを確認
            foreach (TodoItem todo in _viewModel.Todos)
            {
                // 完了済み・期限未設定のタスクは除外
                if (todo.IsCompleted || !todo.DueDate.HasValue)
                {
                    continue;
                }

                // 期限切れ状態を再通知
                todo.NotifyOverdueStatusChanged();
            }
        }

        // 期限切れ状態を定期的に更新するタイマー
        private readonly DispatcherTimer _overdueTimer = new()
        {
            Interval = TimeSpan.FromSeconds(30)
        };

    }
}
