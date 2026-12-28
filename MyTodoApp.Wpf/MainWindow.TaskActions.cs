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
        // 【削除ボタン】がクリックされた時の処理
        private void DeleteButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is not Button button ||
                button.DataContext is not TodoItem todo)
            {
                return;
            }

            // タスク操作メニューを閉じる
            CloseTaskActionsPopup(button);

            // 削除対象を保存
            _deletingAllTasksListId = null;
            _deletingAllTasksListName = null;
            _deletingTodo = todo;

            // 入力フォームが開いていた場合は終了
            if (TaskInputPanel.Visibility == Visibility.Visible)
            {
                ResetInputMode();
                ResetInputForm();
            }

            // 入力フォームと通常案内を非表示
            TaskInputPanel.Visibility = Visibility.Collapsed;
            InputPanelGuidePanel.Visibility = Visibility.Collapsed;

            // 削除確認メッセージ
            InputPanelHeaderTextBlock.Text = "削除の確認";

            BubbleDeleteConfirmationTextBlock.Text =
                $"「{todo.Title}」を削除しますか？\n" +
                "この操作は取り消せません。";

            // 確認ボタン
            ConfirmTaskDeleteButton.Content = "削除";

            ConfirmTaskDeleteButton.Style =
                (Style)FindResource("DangerButtonStyle");

            // 削除確認欄を表示
            BubbleDeleteConfirmationPanel.Visibility =
                Visibility.Visible;
        }

        // 【削除確認ボタン】がクリックされたとき
        private void ConfirmTaskDeleteButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // リスト全体の削除が確認された場合
            if (_deletingAllTasksListId.HasValue)
            {
                int listId = _deletingAllTasksListId.Value;
                string listName =
                    _deletingAllTasksListName ?? "選択中のリスト";

                bool allTasksDeleted =
                    _manager.DeleteAllTodosInList(
                        listId,
                        _repository);

                // 確認画面と削除対象をリセット
                BubbleDeleteConfirmationPanel.Visibility =
                    Visibility.Collapsed;

                _deletingAllTasksListId = null;
                _deletingAllTasksListName = null;
                _deletingTodo = null;

                // 削除に失敗した場合
                if (!allTasksDeleted)
                {
                    ShowBubbleMessage(
                        "削除に失敗しました",
                        $"「{listName}」のタスクを削除できませんでした。");

                    return;
                }

                // タスク一覧を更新
                _viewModel.TodosView.Refresh();

                ShowBubbleMessage(
                    "すべてのタスクを削除しました",
                    $"「{listName}」のタスクをすべて削除しました。");

                return;
            }

            // 通常の1件削除
            if (_deletingTodo == null)
            {
                return;
            }

            TodoItem todo = _deletingTodo;

            // データベースからタスクを削除
            bool succeeded = _manager.DeleteTodoById(
                todo.Id,
                _repository);

            // 確認画面を閉じる
            BubbleDeleteConfirmationPanel.Visibility =
                Visibility.Collapsed;

            // 削除対象を解除
            _deletingTodo = null;

            // 失敗した場合
            if (!succeeded)
            {
                ShowBubbleMessage(
                    "削除に失敗しました",
                    $"「{todo.Title}」を削除できませんでした。");

                return;
            }

            // タスク一覧を更新
            _viewModel.TodosView.Refresh();

            // 削除結果を表示
            ShowBubbleMessage(
                "タスクを削除しました",
                $"「{todo.Title}」を削除しました。");
        }

        // 【キャンセルボタン】がクリックされたとき
        private void CancelTaskDeleteButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // リスト全体の削除をキャンセルした場合
            if (_deletingAllTasksListId.HasValue)
            {
                string listName =
                    _deletingAllTasksListName ?? "選択中のリスト";

                // 削除確認欄を閉じる
                BubbleDeleteConfirmationPanel.Visibility =
                    Visibility.Collapsed;

                // 削除対象を解除
                _deletingAllTasksListId = null;
                _deletingAllTasksListName = null;

                ShowBubbleMessage(
                    "削除をキャンセルしました",
                    $"「{listName}」のタスクは削除されていません。");

                return;
            }

            // 通常の1件削除
            if (_deletingTodo == null)
            {
                return;
            }

            TodoItem todo = _deletingTodo;

            // 削除確認欄を閉じる
            BubbleDeleteConfirmationPanel.Visibility =
                Visibility.Collapsed;

            // 削除対象を解除
            _deletingTodo = null;

            ShowBubbleMessage(
                "削除をキャンセルしました",
                $"「{todo.Title}」は削除されていません。");
        }


        // 【お気に入りボタン】がクリックされたとき
        private void FavoriteButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // クリックされたボタンを取得
            if (sender is not Button button)
            {
                return;
            }

            // 対象のタスクを取得
            if (button.DataContext is not TodoItem todo)
            {
                return;
            }

            // お気に入り状態を反転する
            bool newIsFavorite = !todo.IsFavorite;

            // データベースのお気に入り状態を更新
            bool updated = _manager.UpdateTodoFavoriteById(
                todo.Id,
                newIsFavorite,
                _repository);

            // 保存に失敗した場合
            if (!updated)
            {
                MessageBox.Show(
                    "お気に入り状態を保存できませんでした。",
                    "保存エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return;
            }

            // タスク一覧を更新
            _viewModel.TodosView.Refresh();

            if (newIsFavorite)
            {
                ShowBubbleMessage(
                    "タスクをお気に入り登録しました",
                    $"「{todo.Title}」をお気に入り登録しました。");
            }
        }

        // タスク操作メニューを閉じる
        private void CloseTaskActionsPopup(Button menuButton)
        {
            DependencyObject? current = menuButton;

            // 親要素をたどってPopupを探す
            while (current != null)
            {
                if (current is Popup popup)
                {
                    // メニューを閉じる
                    popup.IsOpen = false;

                    // …ボタンの選択状態も解除
                    if (popup.PlacementTarget is ToggleButton toggle)
                    {
                        toggle.IsChecked = false;
                    }

                    return;
                }

                current =
                    LogicalTreeHelper.GetParent(current)
                    ?? VisualTreeHelper.GetParent(current);
            }
        }


        // 【サブタスク開閉ボタン】がクリックされたときの処理
        private void ToggleSubtasksButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // ボタンから親タスクを取得
            if (sender is not Button button ||
                button.DataContext is not TodoItem parent)
            {
                return;
            }

            // ViewModelで表示状態を切り替える
            _viewModel.ToggleSubtasks(parent);
        }

        // 【チェックボックス】がクリックされた時の処理
        private void TaskCheckBox_Click(
            object sender,
            RoutedEventArgs e)
        {
            // チェックボックスを取得
            if (sender is not CheckBox checkBox)
            {
                return;
            }

            // チェックボックスのTodoを取得
            if (checkBox.DataContext is not TodoItem todo)
            {
                return;
            }

            // 現在のチェック状況を取得
            bool isCompleted = checkBox.IsChecked == true;

            // DBの完了状態を更新
            bool updated;

            try
            {
                updated = _manager.UpdateTodoStatusById(
                    todo.Id,
                    isCompleted,
                    _repository);
            }
            catch (Exception)
            {
                updated = false;
            }

            // 更新に失敗した場合
            if (!updated)
            {
                // 変更前の状態に戻す
                todo.IsCompleted = !isCompleted;

                // タスク一覧を更新
                _viewModel.TodosView.Refresh();

                MessageBox.Show(
                    "タスクの完了状態を保存できませんでした。",
                    "保存エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return;
            }

            // 操作結果を報告
            ShowBubbleMessage(
                isCompleted
                    ? "タスクを完了しました"
                    : "タスクを未完了に戻しました",

                isCompleted
                    ? $"「{todo.Title}」を完了にしました。"
                    : $"「{todo.Title}」を未完了にしました。");

            // タスク一覧を更新
            _viewModel.TodosView.Refresh();
        }


        // リスト全体のチェックボックスがクリックされたとき
        private void AllTasksCheckBox_Click(
            object sender,
            RoutedEventArgs e)
        {
            // チェックボックスを取得
            if (sender is not CheckBox checkBox)
            {
                return;
            }

            // リストモードでなければ何もしない
            if (!_viewModel.SelectedListId.HasValue)
            {
                return;
            }

            // 現在のリストID
            int listId = _viewModel.SelectedListId.Value;

            // すべて完了している場合は未完了にする
            // それ以外の場合はすべて完了にする
            bool isCompleted =
                _viewModel.CurrentListCompletionState != true;

            // 現在のリストに所属する親タスクを取得
            var rootTodos = _viewModel.Todos
                .Where(todo =>
                    todo.ListId == listId &&
                    !todo.ParentId.HasValue)
                .ToList();

            // 対象タスクがない場合
            if (rootTodos.Count == 0)
            {
                checkBox.GetBindingExpression(
                    ToggleButton.IsCheckedProperty)?.UpdateTarget();

                return;
            }

            // 各親タスクの完了状態を更新
            foreach (TodoItem todo in rootTodos)
            {
                bool updated = _manager.UpdateTodoStatusById(
                    todo.Id,
                    isCompleted,
                    _repository);

                // 保存に失敗した場合
                if (!updated)
                {
                    // チェックボックスの表示を戻す
                    checkBox.GetBindingExpression(
                        ToggleButton.IsCheckedProperty)?.UpdateTarget();

                    _viewModel.TodosView.Refresh();

                    MessageBox.Show(
                        "一部のタスクの保存に失敗しました。状態を確認してください。",
                        "保存エラー",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return;
                }
            }

            // タスク一覧を更新
            _viewModel.TodosView.Refresh();

            // 操作結果をふきだしに表示
            ShowBubbleMessage(
                isCompleted
                    ? "すべてのタスクを完了しました"
                    : "すべてのタスクを未完了にしました",

                $"「{_viewModel.CurrentListName}」のタスクを" +
                $"すべて{(isCompleted ? "完了" : "未完了")}にしました。");
        }

        // リスト操作メニューを開く
        private void AllTasksMenuButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is not Button button ||
                button.ContextMenu == null)
            {
                return;
            }

            button.ContextMenu.PlacementTarget = button;
            button.ContextMenu.Placement = PlacementMode.Bottom;
            button.ContextMenu.IsOpen = true;
        }

        // 「すべて削除」が選択されたとき
        private void DeleteAllTasksMenuItem_Click(
            object sender,
            RoutedEventArgs e)
        {
            // リストが選択されていない場合は何もしない
            if (!_viewModel.SelectedListId.HasValue ||
                BubbleDeleteConfirmationPanel.Visibility
                    == Visibility.Visible)
            {
                return;
            }

            int listId = _viewModel.SelectedListId.Value;

            // タスクがない場合は何もしない
            if (!_viewModel.Todos.Any(todo => todo.ListId == listId))
            {
                return;
            }

            string listName = _viewModel.CurrentListName;

            // 削除対象を保存
            _deletingTodo = null;
            _deletingAllTasksListId = listId;
            _deletingAllTasksListName = listName;

            // 入力フォームが開いていた場合は終了
            if (TaskInputPanel.Visibility == Visibility.Visible)
            {
                ResetInputMode();
                ResetInputForm();
            }

            // 入力フォームと通常案内を非表示
            TaskInputPanel.Visibility = Visibility.Collapsed;
            InputPanelGuidePanel.Visibility = Visibility.Collapsed;

            // 削除確認メッセージ
            InputPanelHeaderTextBlock.Text = "すべて削除の確認";

            BubbleDeleteConfirmationTextBlock.Text =
                $"「{listName}」のタスクをすべて削除しますか？\n" +
                "サブタスクもすべて削除されます。\n" +
                "この操作は取り消せません。";

            // 確認ボタン
            ConfirmTaskDeleteButton.Content = "すべて削除";

            ConfirmTaskDeleteButton.Style =
                (Style)FindResource("DangerButtonStyle");

            // 削除確認欄を表示
            BubbleDeleteConfirmationPanel.Visibility =
                Visibility.Visible;
        }
    }
}
