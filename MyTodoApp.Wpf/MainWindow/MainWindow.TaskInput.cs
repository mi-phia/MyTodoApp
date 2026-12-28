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
        // 【追加ボタン】がクリックされたときの処理
        private void AddButtun_Click(
            object sender,
            RoutedEventArgs e)
        {
            // タスク名を取得
            string taskTitle = TaskInputTextBox.Text.Trim();

            // 空欄チェック
            if (string.IsNullOrWhiteSpace(taskTitle))
            {
                MessageBox.Show("タスク名を入力してください");
                return;
            }

            // 期限を取得
            DateTime? dueDate = DueDatePicker.SelectedDate;

            // 時刻を取得
            TimeOnly? dueTime = null;

            // 入力された文字列を取得
            string dueTimeText = DueTimeTextBox.Text.Trim();

            // 時刻が入力されている場合
            if (!string.IsNullOrEmpty(dueTimeText))
            {
                // HH:mm形式か確認
                if (!TimeOnly.TryParseExact(
                    dueTimeText,
                    "HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out TimeOnly parsedDueTime))
                {
                    MessageBox.Show(
                        "時刻は09:30のように入力してください。",
                        "入力内容の確認",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                // 正しい時刻を設定
                dueTime = parsedDueTime;
            }

            // 優先度の選択番号を取得
            int priorityIndex = PriorityComboBox.SelectedIndex;

            // 不適切な優先度かをチェック
            if (priorityIndex < 0 || priorityIndex > 2)
            {
                MessageBox.Show(
                    "優先度を選択してください。",
                    "入力内容の確認",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // 選択番号をTodoPriorityに変換
            // (1ずつズレているのに注意)
            TodoPriority priority = PriorityComboBox.SelectedIndex switch
            {
                0 => TodoPriority.Low,
                1 => TodoPriority.Medium,
                2 => TodoPriority.High,
                _ => TodoPriority.Medium
            };

            // 選択されているタグ(ID)を取得
            List<int> selectedTagIds = new();

            foreach (object item in TagSelectionListBox.SelectedItems)
            {
                if (item is Tag tag)
                {
                    selectedTagIds.Add(tag.Id);
                }
            }

            // 操作結果の報告内容
            string reportHeader;
            string reportBody;

            // 編集か追加かで処理を分ける
            if (_editingTodo != null)
            {
                // 既存のタスクを編集
                bool updated = _manager.UpdateTodoDetails(
                    _editingTodo.Id,
                    taskTitle,
                    dueDate,
                    priority,
                    _repository,
                    selectedTagIds,
                    dueTime);

                // 編集作業の操作結果を報告
                if (!updated)
                {
                    MessageBox.Show("タスクを更新できませんでした。");
                    return;
                }

                // タスク一覧の表示を更新
                _viewModel.TodosView.Refresh();

                reportHeader = "タスクを更新しました";

                reportBody =
                    $"「{taskTitle}」の更新に成功しました。";
            }
            else
            {
                // サブタスクなら親タスクのIDを取得
                int? parentId = _subtaskParent?.Id;

                // 新規のタスクを追加
                _manager.AddTodo(
                    taskTitle,
                    _repository,
                    dueDate,
                    priority,
                    selectedTagIds,
                    parentId,
                    _viewModel.SelectedListId,
                    dueTime);

                // タスク一覧の表示を更新
                _viewModel.TodosView.Refresh();

                // 追加作業の操作結果を報告
                if (_subtaskParent != null)
                {
                    reportHeader = "サブタスクを追加しました";

                    reportBody =
                        $"「{taskTitle}」を「{_subtaskParent.Title}」のサブタスクとして追加しました。";
                }
                else
                {
                    reportHeader = "タスクを追加しました";

                    reportBody =
                        $"「{taskTitle}」の追加に成功しました。";
                }
            }

            // 入力フォームをリセット
            ResetInputForm();
            ResetInputMode();

            // 操作結果をふきだしに表示
            ShowInputPanelGuide(
                reportHeader,
                reportBody,
                "ウナ仮3.png");
        }

        // 【リセットボタン】がクリックされたときの処理
        private void ResetButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 入力フォームをリセット
            ResetInputForm();
        }

        // 【キャンセルボタン】がクリックされたときの処理
        private void CancelTaskInputButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 入力内容をリセット
            ResetInputForm();
            ResetInputMode();

            // ふきだしを元に戻す
            ShowInputPanelGuide();
        }


        // 入力フォームをリセットする処理
        private void ResetInputForm()
        {
            // タスク名を空欄にする
            TaskInputTextBox.Clear();

            // 期限を未設定にする
            DueDatePicker.SelectedDate = null;

            // 時刻を未設定にする
            DueTimeTextBox.Clear();

            // 優先度を「中」に戻す
            PriorityComboBox.SelectedIndex = 1;

            // タグの選択を解除
            TagSelectionListBox.SelectedItems.Clear();
        }

        //入力モードをリセットする処理
        private void ResetInputMode()
        {
            // 編集モードを解除
            _editingTodo = null;

            // サブタスク追加モードを解除
            _subtaskParent = null;

            // ボタンの表示を「追加」に戻す
            AddButton.Content = "追加";
        }


        // 【編集ボタン】がクリックされた時の処理
        private void EditButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // クリックされたボタンを取得
            if (sender is not Button button ||
                button.DataContext is not TodoItem todo)
            {
                return;
            }

            // タスク操作メニューを閉じる
            CloseTaskActionsPopup(button);

            // 以前の入力状態をリセット
            ResetInputForm();
            ResetInputMode();

            // 編集対象を保持
            _editingTodo = todo;

            // 入力フォームを表示する
            ShowTaskInputPanel();

            // 情報をフォームに設定
            TaskInputTextBox.Text = todo.Title;
            DueDatePicker.SelectedDate = todo.DueDate;
            DueTimeTextBox.Text =
                todo.DueTime?.ToString("HH:mm") ?? "";
            PriorityComboBox.SelectedIndex = todo.Priority switch
            {
                TodoPriority.Low => 0,
                TodoPriority.Medium => 1,
                TodoPriority.High => 2,
                _ => 1
            };

            // タグの選択状態をリセット
            TagSelectionListBox.SelectedItems.Clear();

            // タスクに付いているタグを選択状態にする
            foreach (Tag taskTag in todo.Tags)
            {
                foreach (Tag availableTag in _viewModel.AvailableTags)
                {
                    if (availableTag.Id == taskTag.Id)
                    {
                        TagSelectionListBox.SelectedItems.Add(
                            availableTag);
                    }
                }
            }

            // 入力欄にフォーカスを戻す
            TaskInputTextBox.Focus();
            TaskInputTextBox.SelectAll();

            // ボタンの表示を更新に変更
            AddButton.Content = "更新";
        }

        // 【サブタスク追加ボタン】がクリックされたときの処理
        private void AddSubtaskButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // クリックされたボタンから親タスクを取得
            if (sender is not Button button ||
                button.DataContext is not TodoItem parent)
            {
                return;
            }

            // タスク操作メニューを閉じる
            CloseTaskActionsPopup(button);

            // サブタスクを親にすることはできない
            if (parent.IsSubtask)
            {
                return;
            }

            // 以前の入力状態をリセット
            ResetInputForm();
            ResetInputMode();

            // 追加先の親タスクを保存
            _subtaskParent = parent;

            // 入力フォームを表示する
            ShowTaskInputPanel();

            // 入力欄にフォーカス
            TaskInputTextBox.Focus();
        }

        // 【タスク追加ボタン】がクリックされたときの処理
        private void OpenTaskInputPanelButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 入力フォームを表示する
            ShowTaskInputPanel();
        }

    }
}
