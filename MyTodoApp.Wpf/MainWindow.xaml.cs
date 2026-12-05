using MyTodoApp;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Windows.Media;

namespace MyTodoApp.Wpf
{
    public partial class MainWindow : Window
    {
        // DB操作用
        private readonly TodoRepository _repository = new();

        // タスク管理用
        private readonly TodoManager _manager = new();

        // ViewModel用
        private readonly TodoListViewModel _viewModel;

        // 編集対象のタスク
        private TodoItem? _editingTodo;

        // 削除対象のタスク
        private TodoItem? _deletingTodo;

        // サブタスクの追加先となる親タスク
        private TodoItem? _subtaskParent;

        // 編集中のタグID
        private int? _editingTagId;

        // ウィンドウ設定の保存先
        private readonly string _windowSettingsPath =
            System.IO.Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "MyTodoApp",
                "window-settings.json");

        // サイドバーが折りたたまれているか
        private bool _isSidebarCollapsed = false;

        // コンストラクター
        public MainWindow()
        {
            // 画面の部品に関する初期化処理
            InitializeComponent();

            // DBに関する初期化処理
            _repository.InitializeDatabase();

            // 前回のウィンドウ設定を読み込む
            LoadWindowSettings();

            // DBからタスクを読み込む
            _manager.LoadTodosFromDatabase(_repository);

            // ViewModelを作成
            _viewModel = new TodoListViewModel(
                _manager,
                _repository);

            // DataContextにViewModelを設定
            DataContext = _viewModel;
        }

// 以下、イベント
        // 追加ボタンがクリックされたときの処理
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

            // 期限のバリデーション
            if (dueDate.HasValue &&
                dueDate.Value.Date < DateTime.Today)
            {
                MessageBox.Show(
                    "期限には今日以降の日付を設定してください。",
                    "入力内容の確認",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // 優先度の選択番号を取得
            int priorityIndex = PriorityComboBox.SelectedIndex;

            // 優先度のバリデーション
            if (priorityIndex < 0 || priorityIndex > 2)
            {
                MessageBox.Show(
                    "優先度を選択してください。" ,
                    "入力内容の確認",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // 選択番号をTodoPriorityに変換
                // (1ずつズレているのに注意！)
            TodoPriority priority = PriorityComboBox.SelectedIndex switch
            {
                0 => TodoPriority.Low,
                1 => TodoPriority.Medium,
                2 => TodoPriority.High,
                _ => TodoPriority.Medium
            };

            // 選択されているタグのIDを取得
            List<int> selectedTagIds = new();

            foreach (object item in TagSelectionListBox.SelectedItems)
            {
                if (item is Tag tag)
                {
                    selectedTagIds.Add(tag.Id);
                }
            }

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
                    selectedTagIds);

                if (!updated)
                {
                    MessageBox.Show("タスクを更新できませんでした。");
                    return;
                }

                TaskStatusTextBlock.Text =
                    $"「{taskTitle}」を更新しました。";
            }
            else
            {
                // 親IDを指定してタスクを追加
                int? parentId = _subtaskParent?.Id;

                _manager.AddTodo(
                    taskTitle,
                    _repository,
                    dueDate,
                    priority,
                    selectedTagIds,
                    parentId);

                // 一覧の表示条件を再評価
                _viewModel.TodosView.Refresh();

                if (_subtaskParent != null)
                {
                    TaskStatusTextBlock.Text =
                        $"「{taskTitle}」を「{_subtaskParent.Title}」のサブタスクとして追加しました。";
                }
                else
                {
                    TaskStatusTextBlock.Text =
                        $"「{taskTitle}」を追加しました。";
                }
            }

            // 入力フォームをリセット
            ResetInputForm();

            // 入力フォームを非表示にする
            TaskInputPanel.Visibility = Visibility.Collapsed;

            // 案内文を表示
            InputPanelGuidePanel.Visibility = Visibility.Visible;

            // 見出しを変更
            InputPanelHeaderTextBlock.Text = "初期見出し";

        }
        // タスク入力フォームの表示を切り替える
        private void OpenTaskInputPanelButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 現在の表示状態を確認
            if (TaskInputPanel.Visibility == Visibility.Visible)
            {
                // 入力フォームを閉じる
                TaskInputPanel.Visibility = Visibility.Collapsed;

                // 案内文を表示
                InputPanelGuidePanel.Visibility = Visibility.Visible;

                // 見出しを変更
                InputPanelHeaderTextBlock.Text = "初期見出し";
            }
            else
            {
                // 入力フォームを開く
                TaskInputPanel.Visibility = Visibility.Visible;

                // 案内文を隠す
                InputPanelGuidePanel.Visibility = Visibility.Collapsed;

                // 見出しを変更
                // 操作内容に応じて見出しを変更
                if (_editingTodo != null)
                {
                    // 編集中の場合
                    InputPanelHeaderTextBlock.Text =
                        $"「{_editingTodo.Title}」を編集します";
                }
                else if (_subtaskParent != null)
                {
                    // サブタスク追加中の場合
                    InputPanelHeaderTextBlock.Text =
                        $"「{_subtaskParent.Title}」にタスクを追加します";
                }
                else
                {
                    // 通常のタスク追加の場合
                    InputPanelHeaderTextBlock.Text =
                        "タスクを追加しますか？";
                }

                // タスク名の入力欄にフォーカス
                TaskInputTextBox.Focus();
            }
        }

        // サブタスク追加ボタン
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

            // サブタスクを親にすることはできない
            if (parent.IsSubtask)
            {
                return;
            }

            // 編集中なら編集モードを解除
            if (_editingTodo != null)
            {
                ResetInputForm();
            }

            // 追加先の親タスクを保存
            _subtaskParent = parent;

            // 入力フォームを表示
            TaskInputPanel.Visibility = Visibility.Visible;

            // 案内文を隠す
            InputPanelGuidePanel.Visibility = Visibility.Collapsed;

            // 見出しを親タスク名に変更
            InputPanelHeaderTextBlock.Text =
                $"「{parent.Title}」にタスクを追加します";



            // ボタンの表示を変更
            AddButton.Content = "追加";

            // 入力欄にフォーカス
            TaskInputTextBox.Focus();

            // 操作結果
            TaskStatusTextBlock.Text =
                $"「{parent.Title}」のサブタスクを追加しました。";
        }

        // サブタスクの開閉ボタン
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

        // チェックボックスがクリックされた時の処理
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
                // (Checked/Unchecked == true/false)
            bool isCompleted = checkBox.IsChecked == true;

            // DBの完了状態を更新
            bool updated = _manager.UpdateTodoStatusById(
                todo.Id,
                isCompleted,
                _repository);

            if (!updated)
            {
                MessageBox.Show(
                    "タスクの完了状態を保存できませんでした。",
                    "保存エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return;
            }

            //操作結果を表示
            if (isCompleted)
            {
                TaskStatusTextBlock.Text =
                    $"「{todo.Title}」を完了にしました。";
            }
            else 
            {
                TaskStatusTextBlock.Text =
                    $"「{todo.Title}」を未完了にしました。";
            }

            // 完了状態の変更を絞り込みに反映
            _viewModel.TodosView.Refresh();
        }

        // 編集ボタンがクリックされた時の処理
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

            // 以前の追加モードを解除
            ResetInputForm();

            // 編集対象を保持
            // (他のメソッドで使えるように)
            _editingTodo = todo;

            // 入力フォームを表示
            TaskInputPanel.Visibility = Visibility.Visible;

            // 案内文を隠す
            InputPanelGuidePanel.Visibility = Visibility.Collapsed;

            // 見出しを編集対象のタスク名に変更
            InputPanelHeaderTextBlock.Text =
                $"「{todo.Title}」を編集します";

            // 情報をフォームに設定
            TaskInputTextBox.Text = todo.Title;
            DueDatePicker.SelectedDate = todo.DueDate;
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

            // 操作結果を表示
            TaskStatusTextBlock.Text =
                $"「{todo.Title}」を編集中です。";         
        }

        // 削除ボタンがクリックされた時の処理
        private void DeleteButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // クリックされたボタンを取得
            if(sender is not Button button)
            {
                return;
            }

            // 削除対象のタスクを取得
            if (button.DataContext is not TodoItem todo)
            {
                return;
            }

            // 削除対象を保持
                // (ダイアログ表示後も扱えるように)
            _deletingTodo = todo;

            // 削除確認ダイアログを表示
            MessageBoxResult result = MessageBox.Show(
                $"「{todo.Title}」を削除してもよろしいですか？",
                "削除の確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            // 「はい」が選択された場合
            if (result == MessageBoxResult.Yes)
            {
                // DBから削除する
                bool deleted = _manager.DeleteTodoById(
                    todo.Id,
                    _repository);

                // 削除に失敗した場合
                if (!deleted)
                {
                    MessageBox.Show(
                        "タスクを削除できませんでした。",
                        "削除エラー",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    _deletingTodo = null;
                    return;
                }

                // 削除に成功した場合
                TaskStatusTextBlock.Text =
                    $"「{todo.Title}」を削除しました。";

                _deletingTodo = null;
            }
            // 「いいえ」が選択された場合
            else
            {
                TaskStatusTextBlock.Text =
                    "削除をキャンセルしました。";

                _deletingTodo = null;
            }            
        }

        // 入力リセットボタンがクリックされたときの処理
        private void ResetButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 入力フォームをリセット
            ResetInputForm();

            // 操作結果を表示
            TaskStatusTextBlock.Text =
                "入力内容をリセットしました。";
        }

        // 入力フォームのキャンセルボタン
        private void CancelTaskInputButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 入力内容をリセット
            ResetInputForm();

            // 入力フォームを閉じる
            TaskInputPanel.Visibility = Visibility.Collapsed;

            // 案内文を表示
            InputPanelGuidePanel.Visibility = Visibility.Visible;

            // 見出しを通常状態に戻す
            InputPanelHeaderTextBlock.Text = "初期見出し";

            // 操作結果を表示
            TaskStatusTextBlock.Text =
                "入力をキャンセルしました。";
        }

        // 入力フォームをリセットする処理
        private void ResetInputForm()
        {
            // 編集モードを解除
            _editingTodo = null;

            // サブタスク追加モードを解除
            _subtaskParent = null;


            // タスク名を空欄にする
            TaskInputTextBox.Clear();

            // 期限を未設定にする
            DueDatePicker.SelectedDate = null;

            // 優先度を「中」に戻す
            PriorityComboBox.SelectedIndex = 1;

            // ボタンの表示を「追加」に戻す
            AddButton.Content = "追加";

            // タスク名の入力欄にフォーカスを戻す
            TaskInputTextBox.Focus();

            // タグの選択を解除
            TagSelectionListBox.SelectedItems.Clear();

        }

        // サイドバーのタグ追加・更新ボタン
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

            // 選択されている色を取得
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

                    TaskStatusTextBlock.Text =
                        $"タグ「{tagName}」を更新しました。";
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

                    TaskStatusTextBlock.Text =
                        $"タグ「{tagName}」を追加しました。";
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

        // タグ入力フォームを初期状態に戻す
        private void ResetTagEditor()
        {
            // 編集状態を解除
            _editingTagId = null;

            // タグ名をクリア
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

        // 新しいタグの追加ボタン
        private void AddNewTagButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 編集状態を解除して追加モードにする
            ResetTagEditor();

            // 入力フォームを可視化
            SidebarTagEditorPanel.Visibility = Visibility.Visible;

            // タグ名の入力欄にフォーカス
            SidebarTagNameTextBox.Focus();
            SidebarTagNameTextBox.CaretIndex =
                SidebarTagNameTextBox.Text.Length;

            // 操作結果
            TaskStatusTextBlock.Text =
                "新しいタグを追加できます。";
        }

        // タグ入力のキャンセルボタン
        private void CancelTagEditorButton_Click(object sender, RoutedEventArgs e)
        {
            ResetTagEditor();

            TaskStatusTextBlock.Text = "タグの編集をキャンセルしました。";
        }

        // タグ編集ボタン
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

            // 入力フォームを可視化
            SidebarTagEditorPanel.Visibility = Visibility.Visible;

            // 入力欄にフォーカス
            SidebarTagNameTextBox.Focus();
            SidebarTagNameTextBox.SelectAll();

            // 操作結果
            TaskStatusTextBlock.Text =
                $"タグ「{tag.Name}」を編集中です。";
        }

        // タグをクリックしたときの処理
        private void TagManagementListBox_PreviewMouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            // タグ一覧を取得
            if (sender is not ListBox listBox)
            {
                return;
            }

            // クリックされた場所から親要素をたどる
            DependencyObject? current =
                e.OriginalSource as DependencyObject;

            while (current != null && current != listBox)
            {
                // 編集・削除ボタンが押された場合は
                // 絞り込み解除を行わない
                if (current is Button)
                {
                    return;
                }

                // クリックされたタグの一覧項目を取得
                if (current is ListBoxItem item)
                {
                    // すでに選択されているタグの場合
                    if (item.IsSelected)
                    {
                        // 通常のクリック処理を止める
                        e.Handled = true;

                        // 選択を解除
                        item.IsSelected = false;
                        listBox.SelectedItem = null;

                        // タグの絞り込みを解除
                        _viewModel.SelectedTagId = 0;

                        // 操作結果を表示
                        TaskStatusTextBlock.Text =
                            "タグの絞り込みを解除しました。";
                    }

                    return;
                }

                // さらに親の要素へ移動
                current = VisualTreeHelper.GetParent(current);
            }
        }


        // タグ削除ボタン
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

            // 削除確認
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

                // 操作結果を表示
                TaskStatusTextBlock.Text =
                    $"タグ「{tag.Name}」を削除しました。";

                // 編集中のタグを削除した場合
                if (_editingTagId == tag.Id)
                {
                    ResetTagEditor();
                }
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

        // タスク追加画面からタグ追加フォームを開く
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

            // 既存の追加ボタン処理を利用する
            AddNewTagButton_Click(sender, e);

            // 入力欄が見える位置までスクロール
            SidebarTagNameTextBox.BringIntoView();
        }

        // タグの色を保存
        private void SaveTagColorButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 押されたボタンと対象タグを取得
            if (sender is not Button button ||
                button.DataContext is not Tag tag)
            {
                return;
            }

            try
            {
                // 現在選択されているタグを保持
                int selectedTagId = _viewModel.SelectedTagId;

                // DBの色を更新
                bool updated = _repository.UpdateTagColor(
                    tag.Id,
                    tag.Color);

                if (!updated)
                {
                    MessageBox.Show("タグの色を更新できませんでした。");
                    return;
                }

                // タスク一覧を再読み込み
                _manager.LoadTodosFromDatabase(_repository);

                // タグ一覧を再読み込み
                _viewModel.LoadTags(_repository);

                // 絞り込み条件を維持
                _viewModel.SelectedTagId = selectedTagId;

                // 画面を更新
                _viewModel.TodosView.Refresh();

                // 操作結果を表示
                TaskStatusTextBlock.Text =
                    $"タグ「{tag.Name}」の色を変更しました。";
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"色の保存に失敗しました。\n\n{ex.Message}",
                    "保存エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // タグ名保存ボタン
        private void SaveTagNameButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 対象のタグを取得
            if (sender is not Button button ||
                button.DataContext is not Tag tag)
            {
                return;
            }

            try
            {
                // 現在の名前を保存
                string newName = tag.Name.Trim();

                // 空欄チェック
                if (string.IsNullOrWhiteSpace(newName))
                {
                    MessageBox.Show("タグ名を入力してください。");
                    return;
                }

                // 現在の絞り込み条件を保持
                int selectedTagId = _viewModel.SelectedTagId;

                // DBのタグ名を更新
                bool updated = _repository.UpdateTagName(
                    tag.Id,
                    newName);

                if (!updated)
                {
                    MessageBox.Show("タグが見つかりませんでした。");
                    return;
                }

                // タスク一覧を再読み込み
                _manager.LoadTodosFromDatabase(_repository);

                // タグ一覧を再読み込み
                _viewModel.LoadTags(_repository);

                // 絞り込み条件を維持
                _viewModel.SelectedTagId = selectedTagId;

                // 表示を更新
                _viewModel.TodosView.Refresh();

                TaskStatusTextBlock.Text =
                    $"タグ名を「{newName}」に変更しました。";
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "タグ名の変更",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"タグ名の変更に失敗しました。\n{ex.Message}",
                    "エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // バックアップ関連
        // バックアップ作成ボタンがクリックされたときの処理
        private void BackupButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                // データベースのバックアップを作成
                string backupPath = _repository.BackupDatabase();

                // 操作結果を表示
                TaskStatusTextBlock.Text =
                    "バックアップを作成しました。";

                // 成功メッセージを表示
                MessageBox.Show(
                    $"バックアップを作成しました。\n\n保存先：\n{backupPath}",
                    "バックアップ完了",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                // 失敗した場合
                TaskStatusTextBlock.Text =
                    "バックアップの作成に失敗しました。";

                MessageBox.Show(
                    $"バックアップの作成に失敗しました。\n\n詳細：\n{ex.Message}",
                    "バックアップエラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // バックアップ復元ボタンがクリックされたときの処理
        private void RestoreButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // バックアップ保存フォルダを取得
            string databaseDirectory =
                System.IO.Path.GetDirectoryName(
                    _repository.ShowSavePath())!;

            string backupDirectory =
                System.IO.Path.Combine(
                    databaseDirectory,
                    "Backups");

            // ファイル選択画面を作成
            var dialog = new OpenFileDialog
            {
                Title = "復元するバックアップを選択",

                // SQLiteファイルを選択
                Filter =
                    "バックアップファイル (*.db)|*.db|すべてのファイル (*.*)|*.*",

                // バックアップフォルダを最初に表示
                InitialDirectory = Directory.Exists(backupDirectory)
                    ? backupDirectory
                    : databaseDirectory,

                // ファイル選択時の設定
                CheckFileExists = true,
                Multiselect = false
            };

            // ファイル選択画面を表示
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            // 復元前の確認
            MessageBoxResult result = MessageBox.Show(
                $"次のバックアップから復元します。\n\n" +
                $"{dialog.FileName}\n\n" +
                "現在のタスクは置き換えられます。\n" +
                "復元を実行してもよろしいですか？",

                "バックアップ復元の確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            // 「いいえ」の場合は終了
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                // データベースを復元
                _repository.RestoreDatabase(dialog.FileName);

                // テーブルが不足している場合は作成
                _repository.InitializeDatabase();

                // タスク一覧を再読み込み
                _manager.LoadTodosFromDatabase(_repository);

                // 一覧を更新
                _viewModel.TodosView.Refresh();

                // 検索・絞り込みを初期状態に戻す
                _viewModel.SearchText = "";
                _viewModel.FilterMode = 0;

                // 入力フォームをリセット
                ResetInputForm();

                // 操作結果を表示
                TaskStatusTextBlock.Text =
                    "バックアップから復元しました。";

                // 復元成功メッセージ
                MessageBox.Show(
                    "バックアップから復元しました。\n\n" +
                    "タスク一覧を更新しました。",
                    "復元完了",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                // 復元失敗
                TaskStatusTextBlock.Text =
                    "バックアップの復元に失敗しました。";

                MessageBox.Show(
                    $"バックアップの復元に失敗しました。\n\n" +
                    $"詳細：\n{ex.Message}",
                    "復元エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

// ウィンドウ情報関連
        // ウィンドウを閉じるときの処理
        private void Window_Closing(
            object? sender,
            System.ComponentModel.CancelEventArgs e)
        {
            SaveWindowSettings();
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
                    // 現在の仮想デスクトップの範囲を取得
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

        // ウィンドウ設定を保存するためのクラス
        private sealed class WindowSettings
        {
            public double Width { get; set; }

            public double Height { get; set; }

            // ウィンドウの表示位置
            public double? Left { get; set; }

            public double? Top { get; set; }

            public bool IsMaximized { get; set; }

            // サイドバーの折りたたみ状態
            public bool IsSidebarCollapsed { get; set; }
        }

        // サイドバー開閉ボタン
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
                }
            };

            // アニメーション開始
            SidebarPanel.BeginAnimation(
                FrameworkElement.WidthProperty,
                animation);
        }

        // コンパクトメニューがクリックされたとき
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
            }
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
        }
    }
}