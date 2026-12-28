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
        // タグ入力フォームの【追加ボタン】がクリックされたときの処理
        private void SidebarAddTagButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // タグ名を取得
            string tagName = SidebarTagNameTextBox.Text.Trim();

            // 空欄チェック
            if (string.IsNullOrWhiteSpace(tagName) ||
                tagName == "＃")
            {
                MessageBox.Show(
                    "タグ名を入力してください。",
                    "入力内容の確認",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // 同じ名前のタグが存在しないか確認
            // 編集中の自分自身は除外する
            bool alreadyExists = _viewModel.AvailableTags.Any(
                tag =>
                    tag.Id != (_editingTagId ?? 0) &&
                    string.Equals(
                        tag.Name,
                        tagName,
                        StringComparison.OrdinalIgnoreCase));

            if (alreadyExists)
            {
                MessageBox.Show(
                    "同じ名前のタグが既に存在します。");

                return;
            }

            // 色を取得
            string tagColor =
                SidebarTagColorComboBox.SelectedValue as string
                ?? "#2563EB";

            try
            {
                // 編集モードの場合
                if (_editingTagId.HasValue)
                {
                    int tagId = _editingTagId.Value;

                    // 現在の絞り込み条件を保持
                    int selectedTagId = _viewModel.SelectedTagId;

                    // タグ名を更新
                    bool nameUpdated = _repository.UpdateTagName(
                        tagId,
                        tagName);

                    if (!nameUpdated)
                    {
                        MessageBox.Show(
                            "タグ名を更新できませんでした。");
                        return;
                    }

                    // タグの色を更新
                    bool colorUpdated = _repository.UpdateTagColor(
                        tagId,
                        tagColor);

                    if (!colorUpdated)
                    {
                        MessageBox.Show(
                            "タグの色を更新できませんでした。");
                        return;
                    }

                    // タスク一覧を再読み込み
                    _manager.LoadTodosFromDatabase(_repository);

                    // タグ一覧を再読み込み
                    _viewModel.LoadTags(_repository);

                    // 絞り込み条件を維持
                    _viewModel.SelectedTagId = selectedTagId;

                    // タスク一覧を更新
                    _viewModel.TodosView.Refresh();

                    // 入力フォームを初期状態に戻す
                    ResetTagEditor();

                    // 作業結果を報告
                    ShowBubbleMessage(
                        "タグを編集しました！",
                        $"「{tagName}」を更新しました\nさっそくタスクを登録してみませんか？");
                }
                else
                {
                    // 新しいタグを追加
                    _repository.InsertTag(
                        tagName,
                        tagColor);

                    // タグ一覧を再読み込み
                    _viewModel.LoadTags(_repository);

                    // 入力フォームを初期状態に戻す
                    ResetTagEditor();

                    // 作業結果を報告
                    ShowBubbleMessage(
                        "タグを追加しました！",
                        $"「{tagName}」を追加しました\nさっそくタスクを登録してみませんか？");
                }
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "タグの更新",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"タグの保存に失敗しました。\n{ex.Message}",
                    "タグ保存エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // タグ入力フォームの【キャンセルボタン】がクリックされたときの処理
        private void CancelTagEditorButton_Click(object sender, RoutedEventArgs e)
        {
            // 入力フォームを初期状態に戻す
            ResetTagEditor();
        }

        // タグ入力フォームを初期状態に戻す
        private void ResetTagEditor()
        {
            // 編集状態を解除
            _editingTagId = null;

            // タグ名を初期状態に戻す
            SidebarTagNameTextBox.Text = "＃";

            // 色を初期状態に戻す
            SidebarTagColorComboBox.SelectedIndex = 0;

            // タイトルを戻す
            SidebarTagFormTitleTextBlock.Text = "タグを追加";

            // ボタンを追加に戻す
            SidebarTagSaveButton.Content = "追加";

            // 入力フォームを閉じる
            SidebarTagEditorPanel.Visibility = Visibility.Collapsed;
        }


        // タグ管理画面の【追加ボタン】がクリックされたときの処理
        private void AddNewTagButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // フォームが閉じている場合、または編集中の場合だけ初期化
            if (SidebarTagEditorPanel.Visibility != Visibility.Visible ||
                _editingTagId.HasValue)
            {
                ResetTagEditor();
            }

            // 入力フォームを表示
            SidebarTagEditorPanel.Visibility = Visibility.Visible;

            // タグ名の入力欄にフォーカス
            SidebarTagNameTextBox.Focus();
            SidebarTagNameTextBox.CaretIndex =
                SidebarTagNameTextBox.Text.Length;
        }

        // タグ管理画面の【編集ボタン】がクリックされたときの処理
        private void EditTagButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 選択されているタグを取得
            if (TagManagementListBox.SelectedItem is not Tag tag)
            {
                MessageBox.Show(
                    "編集するタグを選択してください。",
                    "タグ編集",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            // 編集するタグのIDを保存
            _editingTagId = tag.Id;

            // 入力欄にタグ名を設定
            SidebarTagNameTextBox.Text = tag.Name;

            // 色を設定
            SidebarTagColorComboBox.SelectedValue = tag.Color;

            // タイトルを変更
            SidebarTagFormTitleTextBlock.Text = "タグを編集";

            // ボタンを更新に変更
            SidebarTagSaveButton.Content = "更新";

            // 入力フォームを表示
            SidebarTagEditorPanel.Visibility = Visibility.Visible;

            // 入力欄にフォーカス
            SidebarTagNameTextBox.Focus();
            SidebarTagNameTextBox.SelectAll();
        }

        // タグ管理画面の【削除ボタン】がクリックされたときの処理
        private void DeleteTagButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 選択されているタグを取得
            if (TagManagementListBox.SelectedItem is not Tag tag)
            {
                MessageBox.Show(
                    "削除するタグを選択してください。",
                    "タグ削除",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            // 削除確認画面を表示
            MessageBoxResult result = MessageBox.Show(
                $"タグ「{tag.Name}」を削除しますか？\n\n" +
                "このタグとタスクの紐づけが削除されます。\n" +
                "タスク本体は削除されません。",
                "タグ削除の確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            // キャンセルされた場合
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                // DBからタグを削除
                bool deleted = _repository.DeleteTag(tag.Id);

                if (!deleted)
                {
                    MessageBox.Show("タグを削除できませんでした。");
                    return;
                }

                // タスク一覧を再読み込み
                _manager.LoadTodosFromDatabase(_repository);

                // タグ一覧を再読み込み
                _viewModel.LoadTags(_repository);

                // タグの絞り込みを解除
                _viewModel.SelectedTagId = 0;

                // タスク一覧の表示を更新
                _viewModel.TodosView.Refresh();

                // 編集中のタグを削除した場合
                if (_editingTagId == tag.Id)
                {
                    ResetTagEditor();
                }

                // 作業結果を報告
                ShowBubbleMessage(
                    "タグを削除しました！",
                    $"「{tag.Name}」を削除しました");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"タグの削除に失敗しました。\n\n{ex.Message}",
                    "削除エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // タスク追加画面の【タグ追加ボタン】がクリックされたときの処理
        private void OpenTagEditorFromTaskButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // サイドバーが閉じている場合は開く
            if (_isSidebarCollapsed)
            {
                ApplySidebarState(false);
            }

            // タグ管理を展開する
            TagManagementExpander.IsExpanded = true;

            // タグ管理画面の追加ボタン処理を呼び出す
            AddNewTagButton_Click(sender, e);

            // 入力欄が見える位置までスクロール
            SidebarTagNameTextBox.BringIntoView();
        }
    }
}
