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
        // リスト管理画面の【追加ボタン】
        private void AddNewTodoListButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // フォームが閉じている場合、または編集中の場合だけ初期化
            if (SidebarTodoListEditorPanel.Visibility != Visibility.Visible ||
                _editingTodoListId.HasValue)
            {
                ResetTodoListEditor();
            }

            // 入力フォームを表示
            SidebarTodoListEditorPanel.Visibility =
                Visibility.Visible;

            // リスト名の入力欄にフォーカス
            SidebarTodoListNameTextBox.Focus();
        }

        // リスト管理画面の【編集ボタン】
        private void EditTodoListButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 選択されているリストを取得
            if (TodoListSelectionListBox.SelectedItem
                is not TodoList todoList)
            {
                MessageBox.Show(
                    "編集するリストを選択してください。");

                return;
            }

            // 編集対象のIDを保存
            _editingTodoListId = todoList.Id;

            // 入力欄にリスト名を設定
            SidebarTodoListNameTextBox.Text =
                todoList.Name;

            // 入力欄に絵文字を設定
            SidebarTodoListEmojiTextBox.Text =
                todoList.Emoji;

            // ピッカーの表示も現在の絵文字に合わせる
            SidebarTodoListEmojiPicker.Selection =
                string.IsNullOrWhiteSpace(todoList.Emoji)
                    ? "☺"
                    : todoList.Emoji;

            // タイトルを変更
            SidebarTodoListFormTitleTextBlock.Text =
                "リストを編集";

            // ボタンを更新に変更
            SidebarTodoListSaveButton.Content = "更新";

            // 入力フォームを表示
            SidebarTodoListEditorPanel.Visibility =
                Visibility.Visible;

            // 入力欄にフォーカス
            SidebarTodoListNameTextBox.Focus();
            SidebarTodoListNameTextBox.SelectAll();
        }

        // リスト管理画面の【削除ボタン】
        private void DeleteTodoListButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 選択されているリストを取得
            if (TodoListSelectionListBox.SelectedItem
                is not TodoList todoList)
            {
                MessageBox.Show(
                    "削除するリストを選択してください。");

                return;
            }

            // 削除確認
            MessageBoxResult result = MessageBox.Show(
                $"「{todoList.Name}」を削除しますか？\n\n" +
                "このリストに所属するタスクとサブタスクも\n" +
                "すべて削除されます。\n\n" +
                "この操作は取り消せません。",
                "リスト削除の確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            // キャンセルされた場合
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            // 削除対象が現在表示中のリストなら通常一覧に戻す
            if (_viewModel.SelectedListId == todoList.Id)
            {
                _viewModel.SelectedListId = null;
            }

            // リストを削除
            bool deleted = _manager.DeleteTodoList(
                todoList.Id,
                _repository);

            if (!deleted)
            {
                MessageBox.Show(
                    "リストを削除できませんでした。");

                return;
            }

            // 表示を更新
            _viewModel.TodosView.Refresh();

            // 入力フォームを閉じる
            ResetTodoListEditor();

            MessageBox.Show(
                $"「{todoList.Name}」と所属タスクを削除しました。");
        }


        // 絵文字ピッカーで絵文字を選択したとき
        private void SidebarTodoListEmojiPicker_Picked(
            object sender,
            Emoji.Wpf.EmojiPickedEventArgs e)
        {
            // 選択した絵文字を入力欄に設定
            SidebarTodoListEmojiTextBox.Text = e.Emoji;
        }

        // リスト入力フォームの【保存ボタン】
        private void SaveTodoListButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // リスト名を取得
            string listName =
                SidebarTodoListNameTextBox.Text.Trim();

            // 絵文字を取得
            string emoji =
                SidebarTodoListEmojiTextBox.Text.Trim();

            // 空欄チェック
            if (string.IsNullOrWhiteSpace(listName))
            {
                MessageBox.Show(
                    "リスト名を入力してください。",
                    "入力内容の確認",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // 同じ名前のリストが存在しないか確認
            bool alreadyExists = _viewModel.TodoLists.Any(
                item =>
                    item.Id != (_editingTodoListId ?? 0) &&
                    string.Equals(
                        item.Name,
                        listName,
                        StringComparison.OrdinalIgnoreCase));

            if (alreadyExists)
            {
                MessageBox.Show(
                    "同じ名前のリストが既に存在します。");

                return;
            }

            try
            {
                // 編集モードの場合
                if (_editingTodoListId.HasValue)
                {
                    bool updated = _manager.UpdateTodoListName(
                        _editingTodoListId.Value,
                        listName,
                        _repository,
                        emoji);

                    if (!updated)
                    {
                        MessageBox.Show(
                            "リスト名を更新できませんでした。");

                        return;
                    }

                    MessageBox.Show(
                        $"「{listName}」に名前を変更しました。");
                }
                else
                {
                    // 新しいリストを追加
                    TodoList todoList = _manager.AddTodoList(
                        listName,
                        _repository,
                        emoji);

                    // 追加したリストを表示対象にする
                    _viewModel.SelectedListId = todoList.Id;

                    MessageBox.Show(
                        $"「{listName}」を追加しました。");
                }

                // 入力フォームを初期状態に戻す
                ResetTodoListEditor();
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "リストの保存",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"リストの保存に失敗しました。\n{ex.Message}",
                    "保存エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // リスト入力フォームの【キャンセルボタン】
        private void CancelTodoListEditorButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            ResetTodoListEditor();
        }

        // リスト入力フォームを初期状態に戻す
        private void ResetTodoListEditor()
        {
            // 編集状態を解除
            _editingTodoListId = null;

            // 入力欄を空にする
            SidebarTodoListNameTextBox.Clear();

            // 絵文字欄を空にする
            SidebarTodoListEmojiTextBox.Clear();

            // ピッカーの表示を初期状態に戻す
            SidebarTodoListEmojiPicker.Selection = "☺";

            // タイトルを戻す
            SidebarTodoListFormTitleTextBlock.Text =
                "リストを追加";

            // ボタンを追加に戻す
            SidebarTodoListSaveButton.Content = "追加";

            // 入力フォームを閉じる
            SidebarTodoListEditorPanel.Visibility =
                Visibility.Collapsed;
        }


        // 【リストへ移動ボタン】がクリックされたとき
        private void MoveTodoToListButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // クリックされたボタンを取得
            if (sender is not Button button ||
                button.DataContext is not TodoItem todo)
            {
                return;
            }

            // メニューを表示する位置を取得
            UIElement? placementTarget = null;

            DependencyObject? current = button;

            while (current != null)
            {
                if (current is Popup popup)
                {
                    placementTarget = popup.PlacementTarget;
                    break;
                }

                current =
                    LogicalTreeHelper.GetParent(current)
                    ?? VisualTreeHelper.GetParent(current);
            }

            // 元のタスク操作メニューを閉じる
            CloseTaskActionsPopup(button);

            // 移動先を選択するメニューを作成
            ContextMenu moveMenu = new ContextMenu
            {
                PlacementTarget = placementTarget ?? this,
                Placement = PlacementMode.Bottom,

                // 専用デザインを適用
                Style = (Style)FindResource(
                    "TodoListMoveContextMenuStyle")
            };

            // 通常のタスク一覧へ戻す項目
            MenuItem defaultItem = new MenuItem
            {
                Header = "通常のタスク一覧",
                IsEnabled = todo.ListId.HasValue,

                // 専用デザインを適用
                Style = (Style)FindResource(
                    "TodoListMoveMenuItemStyle")
            };

            defaultItem.Click += (_, _) =>
            {
                MoveTodoToList(todo, null);
            };

            moveMenu.Items.Add(defaultItem);

            // 登録済みのリストを追加
            foreach (TodoList list in _viewModel.TodoLists)
            {
                int destinationId = list.Id;

                MenuItem listItem = new MenuItem
                {
                    Header = list.Name,

                    // 現在の所属先は選択できない
                    IsEnabled = todo.ListId != destinationId,

                    // 専用デザインを適用
                    Style = (Style)FindResource(
                        "TodoListMoveMenuItemStyle")
                };

                listItem.Click += (_, _) =>
                {
                    MoveTodoToList(todo, destinationId);
                };

                moveMenu.Items.Add(listItem);
            }

            // メニューを表示
            moveMenu.IsOpen = true;
        }

        // タスクを指定したリストへ移動
        private void MoveTodoToList(
            TodoItem todo,
            int? listId)
        {
            // 移動先の名前を取得
            string destinationName = "通常のタスク一覧";

            if (listId.HasValue)
            {
                TodoList? destinationList = _viewModel.TodoLists
                    .FirstOrDefault(item => item.Id == listId.Value);

                if (destinationList == null)
                {
                    MessageBox.Show("移動先のリストが見つかりません。");
                    return;
                }

                destinationName = destinationList.Name;
            }

            try
            {
                // タスクを移動
                bool moved = _manager.MoveTodoToList(
                    todo.Id,
                    listId,
                    _repository);

                if (!moved)
                {
                    MessageBox.Show("タスクを移動できませんでした。");
                    return;
                }

                // タスク一覧を更新
                _viewModel.TodosView.Refresh();

                // リストの総件数を更新
                _viewModel.RefreshCurrentListTotalCount();

                // 操作結果をふきだしに表示
                ShowBubbleMessage(
                    "タスクを移動しました",
                    $"「{todo.Title}」を「{destinationName}」へ移動しました。");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"タスクの移動に失敗しました。\n{ex.Message}",
                    "移動エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}
