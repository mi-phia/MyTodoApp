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
using System.Windows.Media.Animation;
using System.Windows.Threading;


namespace MyTodoApp.Wpf
{
    public partial class MainWindow : Window
    {
// 初期設定関係
        // repository(DBの操作)の接続用
        private readonly TodoRepository _repository = new();

        // manager(タスクの操作)の接続用
        private readonly TodoManager _manager = new();

        // ViewModel(タスクの表示)の接続用
        private readonly TodoListViewModel _viewModel;


        // 編集対象タスクの保存用
        private TodoItem? _editingTodo;

        // 削除対象タスクの保存用
        private TodoItem? _deletingTodo;

        // 完全削除モードかどうか
        private bool _isPermanentDelete;

        // アーカイブの一括削除モードかどうか
        private bool _isDeletingAllArchivedTodos;

        // 追加先となる親タスクの保存用
        private TodoItem? _subtaskParent;

        // 編集対象タグIDの保存用
        private int? _editingTagId;

        // 編集対象リストIDの保存用
        private int? _editingTodoListId;


        // 現在表示しているテスト番号（-1は未選択）
        private int _currentBubbleTestIndex = -1;

        // サイドバーが折りたたまれているかどうか
        private bool _isSidebarCollapsed = false;

        // ウィンドウ設定の保存先
        private readonly string _windowSettingsPath =
            System.IO.Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "MyTodoApp",
                "window-settings.json");


        // コンストラクター(初期化設定)
        public MainWindow()
        {
            // 画面の部品に関する初期化処理
            InitializeComponent();

            // 時刻選択機能を初期化
            InitializeDueTimePicker();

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

            // ViewModelの表示状態の変更を監視
            _viewModel.PropertyChanged += ViewModel_PropertyChanged;

            // DataContext(参照元)にViewModelを設定
            DataContext = _viewModel;

            // 期限切れ状態の定期更新を開始
            _overdueTimer.Tick += OverdueTimer_Tick;
            _overdueTimer.Start();

            // ウィンドウを閉じたらタイマーを停止
            Closed += (_, _) => _overdueTimer.Stop();
        }


// 以下、イベント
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

            // 重複チェック
            int excludeId = _editingTodo?.Id ?? 0;

            if (_repository.ExistsTodoTitle(
                taskTitle,
                excludeId))
            {
                MessageBox.Show(
                    "同じ名前のタスクが既に登録されています。\n別の名前を入力してください。",
                    "入力内容の確認",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // 期限を取得
            DateTime? dueDate = DueDatePicker.SelectedDate;

            // 期限が過去かをチェック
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
                    "優先度を選択してください。" ,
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
            ShowInputPanelGuide(reportHeader, reportBody);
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

            // アーカイブ内なら完全削除モード
            _isPermanentDelete = _viewModel.ShowArchivedOnly;

            // 見出しと本文を切り替え
            if (_isPermanentDelete)
            {
                // 完全削除の場合
                InputPanelHeaderTextBlock.Text =
                    "完全削除を確認します";

                BubbleDeleteConfirmationTextBlock.Text =
                    $"「{todo.Title}」を完全に削除しますか？\n" +
                    "この操作は取り消せません。";

                ConfirmTaskDeleteButton.Content = "完全削除";

                ConfirmTaskDeleteButton.Style =
                    (Style)FindResource("DangerButtonStyle");
            }
            else
            {
                // アーカイブの場合
                InputPanelHeaderTextBlock.Text =
                    "アーカイブに移動しますか？";

                BubbleDeleteConfirmationTextBlock.Text =
                    $"「{todo.Title}」をアーカイブに移動しますか？\n" +
                    "アーカイブからいつでも元に戻せます。";

                ConfirmTaskDeleteButton.Content = "アーカイブ";

                ConfirmTaskDeleteButton.Style =
                    (Style)FindResource("PrimaryButtonStyle");
            }

            // 削除確認欄を表示
            BubbleDeleteConfirmationPanel.Visibility =
                Visibility.Visible;
        }

    // ふきだしの【確認ボタン】がクリックされたときの処理
        private void ConfirmTaskDeleteButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // アーカイブの一括削除の場合
            if (_isDeletingAllArchivedTodos)
            {
                // 確認画面を閉じる
                BubbleDeleteConfirmationPanel.Visibility =
                    Visibility.Collapsed;

                // 一括削除モードを解除
                _isDeletingAllArchivedTodos = false;

                try
                {
                    // アーカイブをすべて削除
                    int deletedCount =
                        _manager.DeleteAllArchivedTodos(_repository);

                    // タスク一覧を更新
                    _viewModel.TodosView.Refresh();

                    // 削除結果を吹き出しに表示
                    ShowBubbleMessage(
                        "アーカイブをすべて削除しました",
                        $"アーカイブ内のタスクを {deletedCount} 件削除しました。");
                }
                catch (Exception ex)
                {
                    // 削除に失敗した場合
                    ShowBubbleMessage(
                        "一括削除に失敗しました",
                        $"アーカイブの削除中にエラーが発生しました。\n{ex.Message}");
                }

                return;
            }

            // 以下、通常の1件削除の場合
            if (_deletingTodo == null)
            {
                return;
            }

            TodoItem todo = _deletingTodo;

            // 操作モードを取得
            bool isPermanentDelete = _isPermanentDelete;

            bool succeeded;

            if (isPermanentDelete)
            {
                // アーカイブ内なら完全削除
                succeeded = _manager.DeleteTodoById(
                    todo.Id,
                    _repository);
            }
            else
            {
                // 通常一覧ならアーカイブに移動
                succeeded = _manager.UpdateTodoArchiveStatusById(
                    todo.Id,
                    true,
                    _repository);
            }

            // 確認画面を閉じる
            BubbleDeleteConfirmationPanel.Visibility =
                Visibility.Collapsed;

            // 対象を解除
            _deletingTodo = null;
            _isPermanentDelete = false;

            // 失敗した場合
            if (!succeeded)
            {
                ShowBubbleMessage(
                    isPermanentDelete
                        ? "完全削除に失敗しました"
                        : "アーカイブに失敗しました",

                    $"「{todo.Title}」の処理を完了できませんでした。");

                return;
            }

            // タスク一覧を更新
            _viewModel.TodosView.Refresh();

            // 操作結果を表示
            if (isPermanentDelete)
            {
                ShowBubbleMessage(
                    "タスクを完全に削除しました",
                    $"「{todo.Title}」を完全に削除しました。");
            }
            else
            {
                ShowBubbleMessage(
                    "タスクをアーカイブしました",
                    $"「{todo.Title}」をアーカイブに移動しました。");
            }
        }

    // ふきだしの【キャンセルボタン】がクリックされたときの処理
        private void CancelTaskDeleteButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // アーカイブの一括削除をキャンセルする場合
            if (_isDeletingAllArchivedTodos)
            {
                // 一括削除モードを解除
                _isDeletingAllArchivedTodos = false;

                // 確認画面を閉じる
                BubbleDeleteConfirmationPanel.Visibility =
                    Visibility.Collapsed;

                // キャンセル結果を表示
                ShowBubbleMessage(
                    "一括削除をキャンセルしました",
                    "アーカイブ内のタスクは削除されていません。");

                return;
            }

            // 通常の1件削除の場合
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

            // 操作モードをリセット
            _isPermanentDelete = false;

            // キャンセル結果を表示
            ShowBubbleMessage(
                "削除をキャンセルしました",
                $"「{todo.Title}」は削除されていません。");
        }

    // 【アーカイブのすべて削除ボタン】がクリックされたときの処理
        private void DeleteAllArchivedTodosButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // すでに削除確認中なら何もしない
            if (BubbleDeleteConfirmationPanel.Visibility
                == Visibility.Visible)
            {
                return;
            }

            // 削除対象の件数を取得
            int count = _viewModel.ArchivedTodoCount;

            // アーカイブが空の場合
            if (count == 0)
            {
                ShowInputPanelGuide(
                    "アーカイブは空です",
                    "削除するタスクはありません。");

                return;
            }

            // 入力フォームが開いていた場合は終了
            if (TaskInputPanel.Visibility == Visibility.Visible)
            {
                ResetInputForm();
                ResetInputMode();
            }

            // 入力フォームと通常案内を非表示
            TaskInputPanel.Visibility = Visibility.Collapsed;
            InputPanelGuidePanel.Visibility = Visibility.Collapsed;

            // 削除対象を解除
            _deletingTodo = null;

            // 一括削除モードにする
            _isPermanentDelete = false;
            _isDeletingAllArchivedTodos = true;

            // 確認画面の見出し
            InputPanelHeaderTextBlock.Text =
                "アーカイブをすべて削除しますか？";

            // 件数と確認メッセージ
            BubbleDeleteConfirmationTextBlock.Text =
                $"アーカイブ内のタスクは {count} 件あります。\n" +
                "これらをすべて完全に削除しますか？\n" +
                "この操作は取り消せません。";

            // 確認ボタン
            ConfirmTaskDeleteButton.Content = "すべて削除";

            ConfirmTaskDeleteButton.Style =
                (Style)FindResource("DangerButtonStyle");

            // 削除確認欄を表示
            BubbleDeleteConfirmationPanel.Visibility =
                Visibility.Visible;
        }

    // 【アーカイブから元に戻すボタン】がクリックされたときの処理
        private void RestoreArchivedTodoButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // クリックされたボタンからタスクを取得
            if (sender is not Button button ||
                button.DataContext is not TodoItem todo)
            {
                return;
            }

            // タスク操作メニューを閉じる
            CloseTaskActionsPopup(button);

            // 復元対象を決定
            TodoItem restoreTarget = todo;

            // サブタスクの場合
            if (todo.ParentId.HasValue)
            {
                TodoItem? parent = _viewModel.Todos
                    .FirstOrDefault(
                        item => item.Id == todo.ParentId.Value);

                // 親もアーカイブされている場合は
                // 親とサブタスクをまとめて戻す
                if (parent?.IsArchived == true)
                {
                    restoreTarget = parent;
                }
            }

            // アーカイブを解除
            bool restored =
                _manager.UpdateTodoArchiveStatusById(
                    restoreTarget.Id,
                    false,
                    _repository);

            // 失敗した場合
            if (!restored)
            {
                MessageBox.Show(
                    "タスクを元に戻せませんでした。",
                    "復元エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return;
            }

            // タスク一覧を更新
            _viewModel.TodosView.Refresh();

            // 操作結果をふきだしに表示
            ShowBubbleMessage(
                "タスクを元に戻しました",
                $"「{restoreTarget.Title}」を元の一覧に戻しました。");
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

    // 【タスク追加ボタン】がクリックされたときの処理
        private void OpenTaskInputPanelButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 入力フォームを表示する
            ShowTaskInputPanel();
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
            // (Checked/Unchecked == true/false)
            bool isCompleted = checkBox.IsChecked == true;

            // バインド情報を取得
            var checkBinding = checkBox.GetBindingExpression(
                ToggleButton.IsCheckedProperty);

            // DBの完了状態を更新
            bool updated = _manager.UpdateTodoStatusById(
                todo.Id,
                isCompleted,
                _repository);

            if (!updated)
            {
                // 表示を元の状態に戻す
                checkBinding?.UpdateTarget();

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

            // タスク一覧の表示を更新
                // 未完了/完了/期限切れの絞り込みを即座に反映できるように
            _viewModel.TodosView.Refresh();

            // 保存成功後にバインドの更新を確定
            checkBinding?.UpdateSource();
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


//時計関連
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

    // 時計ボタンを押したとき
        private void OpenDueTimePickerButton_Click(object sender, RoutedEventArgs e)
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

    // ポップアップが開いたとき
        private void DueTimePickerPopup_Opened(object? sender, EventArgs e)
        {
            // 時と分をそれぞれ中央付近に表示する
            ScrollSelectedItemToCenter(DueHourListBox);
            ScrollSelectedItemToCenter(DueMinuteListBox);
        }

    // 選択されている項目を中央にスクロールする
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

    // 時刻を決定する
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

    // 時刻をクリアする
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


    // 期限切れ状態を定期的に更新するタイマー
        private readonly DispatcherTimer _overdueTimer = new()
        {
            Interval = TimeSpan.FromSeconds(30)
        };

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

// ふきだし関連
    // ふきだしに入力フォームを表示する
        private void ShowTaskInputPanel()
        {
            // 入力フォームを表示
            TaskInputPanel.Visibility = Visibility.Visible;

            // セリフを非表示
            InputPanelGuidePanel.Visibility = Visibility.Collapsed;

            // 操作内容に応じて見出しを決定
            if (_editingTodo != null)
            {
                InputPanelHeaderTextBlock.Text =
                    $"「{_editingTodo.Title}」を編集しますか？";
            }
            else if (_subtaskParent != null)
            {
                InputPanelHeaderTextBlock.Text =
                    $"「{_subtaskParent.Title}」にタスクを追加しますか？";
            }
            else
            {
                InputPanelHeaderTextBlock.Text =
                    "タスクを追加しますか？";
            }

            // タスク名の入力欄にフォーカス
            TaskInputTextBox.Focus();
        }

    // ふきだしの表示を切り替える
        private void ShowInputPanelGuide(
            string header = "",
            string body = "")
        {
            // 入力フォームを非表示
            TaskInputPanel.Visibility = Visibility.Collapsed;

            // 案内・報告を表示
            InputPanelGuidePanel.Visibility = Visibility.Visible;

            // 見出しと本文を設定
            InputPanelHeaderTextBlock.Text = header;
            InputPanelBodyTextBlock.Text = body;
        }

    // 操作結果をふきだしに表示する
        private void ShowBubbleMessage(
            string header,
            string body)
        {
            // 入力フォームが開いている場合は変更しない
            if (TaskInputPanel.Visibility == Visibility.Visible)
            {
                return;
            }

            // 見出しと本文を設定
            InputPanelHeaderTextBlock.Text = header;
            InputPanelBodyTextBlock.Text = body;

            // ふきだしの案内部分を表示
            InputPanelGuidePanel.Visibility = Visibility.Visible;
        }

    // 画像アイコンがクリックされたとき
        private void BubbleIconButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 入力フォーム表示中は切り替えない
            if (TaskInputPanel.Visibility == Visibility.Visible)
            {
                return;
            }

            // 削除確認中は切り替えない
            if (BubbleDeleteConfirmationPanel.Visibility
                == Visibility.Visible)
            {
                return;
            }

            int nextIndex;

            // 直前と異なる番号をランダムに選ぶ
            do
            {
                nextIndex = Random.Shared.Next(0, 3);

            } while (nextIndex == _currentBubbleTestIndex);

            // 選択した番号を保存
            _currentBubbleTestIndex = nextIndex;

            // 選ばれた内容を表示
            switch (nextIndex)
            {
                case 0:
                    ShowInputPanelGuide(
                        "テスト①",
                        "これはテスト表示①です。");
                    break;

                case 1:
                    ShowInputPanelGuide(
                        "テスト②",
                        "これはテスト表示②です。");
                    break;

                case 2:
                    ShowInputPanelGuide(
                        "テスト③",
                        "これはテスト表示③です。");
                    break;
            }
        }

    // ViewModelの表示状態が変更されたとき
        private void ViewModel_PropertyChanged(
            object? sender,
            PropertyChangedEventArgs e)
        {
            // アーカイブ表示・選択リストの変更以外は無視
            if (e.PropertyName != nameof(TodoListViewModel.ShowArchivedOnly) &&
                e.PropertyName != nameof(TodoListViewModel.SelectedListId))
            {
                return;
            }

            // 削除確認画面が表示されている場合は優先する
            if (BubbleDeleteConfirmationPanel.Visibility
                == Visibility.Visible)
            {
                return;
            }

            // アーカイブを表示している場合
            if (_viewModel.ShowArchivedOnly)
            {
                // アーカイブを開いたときだけ説明を表示
                if (e.PropertyName == nameof(TodoListViewModel.ShowArchivedOnly))
                {
                    // 入力フォームを初期状態に戻す
                    ResetInputForm();
                    ResetInputMode();

                    ShowInputPanelGuide(
                        "アーカイブについて",
                        "削除したタスクは、ここに保管されています。\n" +
                        "「元に戻す」で元の一覧へ戻せます。\n" +
                        "「完全に削除」すると、タスクは復元できません。");
                }

                return;
            }

            // 吹き出しの説明が表示されている場合だけ更新する
            // （入力フォームを勝手に閉じないため）
            if (InputPanelGuidePanel.Visibility != Visibility.Visible)
            {
                return;
            }

            // カスタムリストを表示している場合
            if (_viewModel.SelectedListId.HasValue)
            {
                string listName = _viewModel.CurrentListName;

                ShowInputPanelGuide(
                    listName,
                    $"「{listName}」リストのタスクを表示しています。");
            }
            // 通常のタスク一覧を表示している場合
            else
            {
                ShowInputPanelGuide(
                    "タスク一覧",
                    "タスクを追加したり、編集したりできます。");
            }
        }


// サイドバー関連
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

                case "Favorites":

                    // お気に入りだけを表示する
                    FavoritesToggleButton.IsChecked = true;

                    // お気に入りボタンが見える位置まで移動
                    FavoritesToggleButton.BringIntoView();

                    break;

                case "Backup":

                    // バックアップを展開する
                    BackupExpander.IsExpanded = true;

                    // リスト一覧が見える位置まで移動
                    BackupExpander.BringIntoView();

                    break;

                case "Archive":

                    // アーカイブを表示
                    _viewModel.ShowArchivedOnly = true;

                    // アーカイブ管理を展開する
                    ArchiveManagementExpander.IsExpanded = true;

                    // アーカイブ管理が見える位置まで移動
                    ArchiveManagementExpander.BringIntoView();

                    break;
            }
        }


// タグ関係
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
            // 編集状態を解除
            ResetTagEditor();

            // 入力フォームを表示
            SidebarTagEditorPanel.Visibility = Visibility.Visible;

            // タグ名の入力欄にフォーカス(一文字ずらし)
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

    // タグ管理画面のタグが押されたとき
        private void TagManagementListBox_PreviewMouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            // ListBoxを取得
            if (sender is not ListBox listBox)
            {
                return;
            }

            // ドラッグ情報を初期化
            _tagDragCandidate = null;
            _tagDragCandidateItem = null;
            _tagDragStarted = false;
            _tagWasSelectedOnMouseDown = false;

            // クリックされた場所から親要素をたどる
            DependencyObject? current =
                e.OriginalSource as DependencyObject;

            while (current != null && current != listBox)
            {
                // ボタンが押された場合は対象外
                if (current is Button)
                {
                    return;
                }

                // タグの一覧項目を取得
                if (current is ListBoxItem item)
                {
                    if (item.DataContext is Tag tag)
                    {
                        // ドラッグ対象を保存
                        _tagDragCandidate = tag;

                        _tagDragCandidateItem = item;

                        // マウスを押した位置を保存
                        _tagDragStartPoint = e.GetPosition(listBox);

                        // 押した時点で選択されていたか保存
                        _tagWasSelectedOnMouseDown =
                            item.IsSelected;
                    }

                    return;
                }

                // 親要素へ移動
                current = VisualTreeHelper.GetParent(current);
            }
        }

      
// バックアップ関連
    // 【バックアップ作成ボタン】がクリックされたときの処理
        private void BackupButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                // データベースのバックアップを作成
                string backupPath = _repository.BackupDatabase();

                // 操作結果を報告
                ShowBubbleMessage(
                    "バックアップを作成しました",
                     $"以下のファイルに、バックアップを作成しました。\n\n保存先：\n{backupPath}");
            }
            catch (Exception ex)
            {
                // 失敗した場合
                ShowBubbleMessage(
                    "バックアップに失敗しました…",
                    $"バックアップの作成に失敗しました。\n\n詳細：\n{ex.Message}");
            }
        }

    // 【バックアップ復元ボタン】がクリックされたときの処理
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

            // ファイル選択画面を表示
            var dialog = new OpenFileDialog
            {
                Title = "復元するバックアップを選択",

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
                ResetInputMode();

                // ふきだしを元に戻す(?)
                ShowInputPanelGuide();

                // 操作結果を表示
                ShowBubbleMessage(
                    "バックアップを復元しました",
                    "指定されたバックアップデータを読み込みました");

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
                // 復元失敗メッセージ


                MessageBox.Show(
                    $"バックアップの復元に失敗しました。\n\n" +
                    $"詳細：\n{ex.Message}",
                    "復元エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


// リスト関連
    // リストが押されたとき
        private void TodoListSelectionListBox_PreviewMouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            // ListBoxを取得
            if (sender is not ListBox listBox)
            {
                return;
            }

            // ドラッグ情報を初期化
            _listDragCandidate = null;
            _listDragCandidateItem = null;
            _listDragStarted = false;
            _listWasSelectedOnMouseDown = false;

            // クリックされた項目を取得
            ListBoxItem? clickedItem =
                GetTodoListBoxItem(
                    e.OriginalSource as DependencyObject,
                    listBox);

            // リストを取得
            if (clickedItem?.DataContext is TodoList todoList)
            {
                // ドラッグ対象を保存
                _listDragCandidate = todoList;

                _listDragCandidateItem = clickedItem;

                // マウスを押した位置を保存
                _listDragStartPoint = e.GetPosition(listBox);

                // 押した時点で選択されていたか保存
                _listWasSelectedOnMouseDown =
                    clickedItem.IsSelected;
            }
        }

    // リスト管理画面の【追加ボタン】
        private void AddNewTodoListButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 入力フォームを初期状態に戻す
            ResetTodoListEditor();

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


// ウィンドウ情報関連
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


// ドラッグ変数関連
        // タグのドラッグ開始位置
        private Point _tagDragStartPoint;

        // ドラッグ対象のタグ
        private Tag? _tagDragCandidate;

        // ドラッグ対象のListBoxItem
        private ListBoxItem? _tagDragCandidateItem;

        // ドラッグが開始されたか
        private bool _tagDragStarted;

        // マウスを押したとき、タグが選択済みだったか
        private bool _tagWasSelectedOnMouseDown;


        // リストのドラッグ開始位置
        private Point _listDragStartPoint;

        // ドラッグ対象のリスト
        private TodoList? _listDragCandidate;

        // ドラッグ対象のListBoxItem
        private ListBoxItem? _listDragCandidateItem;

        // ドラッグが開始されたか
        private bool _listDragStarted;

        // マウスを押したとき、リストが選択済みだったか
        private bool _listWasSelectedOnMouseDown;

        // タスクのドラッグ開始位置
        private Point _taskDragStartPoint;

        // ドラッグ対象のタスク
        private TodoItem? _taskDragCandidate;

        // ドラッグが開始されたかどうか
        private bool _taskDragStarted;

        // ドロップ先として強調表示しているタスク
        private ListBoxItem? _taskDropTargetItem;

        // 強調表示するタスクの枠
        private Border? _taskDropTargetBorder;

// ドラッグ処理関係
        // タスクのドラッグが始まったとき
        private void TaskListBox_PreviewMouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            // 前回のドラッグ情報をリセット
            ResetTaskDragState();

            // 手動順で、絞り込みがない場合だけ許可
            if (_viewModel.SortMode != 3 ||
                !string.IsNullOrWhiteSpace(_viewModel.SearchText) ||
                _viewModel.FilterMode != 0 ||
                _viewModel.SelectedTagId != 0 ||
                _viewModel.ShowFavoritesOnly ||
                _viewModel.ShowArchivedOnly)
            {
                return;
            }

            // 6つの点の上で押されたか確認
            DependencyObject? source =
                e.OriginalSource as DependencyObject;

            if (!IsTaskDragHandle(source))
            {
                return;
            }

            // 押されたタスクを取得
            ListBoxItem? item =
                ItemsControl.ContainerFromElement(
                    TaskListBox,
                    source) as ListBoxItem;

            if (item?.DataContext is not TodoItem todo)
            {
                return;
            }

            // ドラッグ対象と開始位置を記録
            _taskDragCandidate = todo;
            _taskDragStartPoint = e.GetPosition(TaskListBox);
        }

        // マウスが動いたとき
        private void TaskListBox_PreviewMouseMove(
            object sender,
            MouseEventArgs e)
        {
            // 対象がない、またはドラッグ中なら何もしない
            if (_taskDragCandidate == null ||
                _taskDragStarted ||
                e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            // 現在のマウス位置
            Point currentPosition = e.GetPosition(TaskListBox);

            // 一定以上動いたか確認
            if (Math.Abs(currentPosition.X - _taskDragStartPoint.X)
                    < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(currentPosition.Y - _taskDragStartPoint.Y)
                    < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            // ドラッグ開始
            _taskDragStarted = true;

            // ドラッグ対象の表示部品を取得
            ListBoxItem? draggedItem =
                TaskListBox.ItemContainerGenerator.ContainerFromItem(
                    _taskDragCandidate) as ListBoxItem;

            // ドラッグ中は少し透明にする
            if (draggedItem != null)
            {
                draggedItem.Opacity = 0.45;
            }

            try
            {
                DragDrop.DoDragDrop(
                    TaskListBox,
                    _taskDragCandidate,
                    DragDropEffects.Move);
            }
            finally
            {
                // ドラッグ終了後は元の表示に戻す
                if (draggedItem != null)
                {
                    draggedItem.ClearValue(UIElement.OpacityProperty);
                }

                ResetTaskDragState();
            }
        }

        // マウスボタンを離したとき
        private void TaskListBox_PreviewMouseLeftButtonUp(
            object sender,
            MouseButtonEventArgs e)
        {
            ResetTaskDragState();
        }

        // ドラッグ用アイコンの上で押されたか確認
        private bool IsTaskDragHandle(DependencyObject? element)
        {
            while (element != null && element != TaskListBox)
            {
                if (element is FrameworkElement frameworkElement &&
                    frameworkElement.Name == "TaskDragHandle")
                {
                    return true;
                }

                element = VisualTreeHelper.GetParent(element);
            }

            return false;
        }

        // ドラッグ情報をリセット
        private void ResetTaskDragState()
        {
            // ドロップ先の強調表示を解除
            ClearTaskDropTargetHighlight();

            _taskDragCandidate = null;
            _taskDragStarted = false;
            _taskDragStartPoint = new Point();
        }

        // 手動並び替えが可能な状態か確認
        private bool CanManuallyReorderTasks()
        {
            return
                _viewModel.SortMode == 3 &&
                string.IsNullOrWhiteSpace(_viewModel.SearchText) &&
                _viewModel.FilterMode == 0 &&
                _viewModel.SelectedTagId == 0 &&
                !_viewModel.ShowFavoritesOnly &&
                !_viewModel.ShowArchivedOnly;
        }

        // ドロップ先のタスクを取得
        private TodoItem? GetTaskDropTarget(DragEventArgs e)
        {
            DependencyObject? source =
                e.OriginalSource as DependencyObject;

            ListBoxItem? item =
                ItemsControl.ContainerFromElement(
                    TaskListBox,
                    source) as ListBoxItem;

            return item?.DataContext as TodoItem;
        }

        // ドラッグ中の処理
        private void TaskListBox_DragOver(
            object sender,
            DragEventArgs e)
        {
            if (!CanManuallyReorderTasks() ||
                !e.Data.GetDataPresent(typeof(TodoItem)))
            {
                ClearTaskDropTargetHighlight();

                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }

            TodoItem? draggedTodo =
                e.Data.GetData(typeof(TodoItem)) as TodoItem;

            TodoItem? targetTodo =
                GetTaskDropTarget(e);

            // ドラッグ対象を確認
            if (draggedTodo == null || draggedTodo.IsArchived)
            {
                ClearTaskDropTargetHighlight();
                e.Effects = DragDropEffects.None;
            }
            // 空白部分なら末尾への移動を許可
            else if (targetTodo == null)
            {
                ClearTaskDropTargetHighlight();
                e.Effects = DragDropEffects.Move;
            }
            // 移動できないタスクの場合
            else if (
                draggedTodo.Id == targetTodo.Id ||
                targetTodo.IsArchived ||
                draggedTodo.ListId != targetTodo.ListId ||
                draggedTodo.ParentId != targetTodo.ParentId)
            {
                ClearTaskDropTargetHighlight();
                e.Effects = DragDropEffects.None;
            }
            else
            {
                // ドロップ先の行を取得
                ListBoxItem? targetItem =
                    ItemsControl.ContainerFromElement(
                        TaskListBox,
                        e.OriginalSource as DependencyObject)
                    as ListBoxItem;

                // ドロップ先を強調表示
                SetTaskDropTargetHighlight(targetItem);

                e.Effects = DragDropEffects.Move;
            }

            e.Handled = true;
        }

        // ドロップしたときの処理
        private void TaskListBox_Drop(
            object sender,
            DragEventArgs e)
        {
            if (!CanManuallyReorderTasks())
            {
                return;
            }

            // 移動するタスク
            TodoItem? draggedTodo =
                e.Data.GetData(typeof(TodoItem)) as TodoItem;

            // ドロップ先のタスク
            TodoItem? targetTodo =
                GetTaskDropTarget(e);

            if (draggedTodo == null || draggedTodo.IsArchived)
            {
                return;
            }

            // タスク上にドロップした場合は同じグループか確認
            if (targetTodo != null &&
                (targetTodo.IsArchived ||
                 draggedTodo.Id == targetTodo.Id ||
                 draggedTodo.ListId != targetTodo.ListId ||
                 draggedTodo.ParentId != targetTodo.ParentId))
            {
                return;
            }

            // 同じ親・同じリストのタスクだけ取得
            List<TodoItem> siblings = _viewModel.Todos
                .Where(todo =>
                    todo.ListId == draggedTodo.ListId &&
                    todo.ParentId == draggedTodo.ParentId &&
                    !todo.IsArchived)
                .OrderBy(todo => todo.SortOrder)
                .ThenBy(todo => todo.Id)
                .ToList();

            // 移動前の位置
            int oldIndex = siblings.FindIndex(
                todo => todo.Id == draggedTodo.Id);

            if (oldIndex < 0)
            {
                return;
            }

            int newIndex;

            // 空白部分にドロップした場合は末尾
            if (targetTodo == null)
            {
                newIndex = siblings.Count - 1;
            }
            else
            {
                // ドロップ先の位置
                int targetIndex = siblings.FindIndex(
                    todo => todo.Id == targetTodo.Id);

                if (targetIndex < 0)
                {
                    return;
                }

                ListBoxItem? targetItem =
                    ItemsControl.ContainerFromElement(
                        TaskListBox,
                        e.OriginalSource as DependencyObject)
                    as ListBoxItem;

                if (targetItem == null)
                {
                    return;
                }

                // ドロップ位置を取得
                Point position = e.GetPosition(targetItem);

                // 上半分なら前、下半分なら後ろ
                newIndex = targetIndex;

                if (position.Y >= targetItem.ActualHeight / 2)
                {
                    newIndex++;
                }

                // 元の位置を取り除く影響を補正
                if (oldIndex < newIndex)
                {
                    newIndex--;
                }
            }

            // 移動がない場合は終了
            if (oldIndex == newIndex)
            {
                return;
            }

            // 並び替え
            siblings.RemoveAt(oldIndex);

            newIndex = Math.Clamp(
                newIndex,
                0,
                siblings.Count);

            siblings.Insert(
                newIndex,
                draggedTodo);

            // データベースに保存
            try
            {
                _repository.UpdateTodoSortOrders(siblings);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"並び替えの保存に失敗しました。\n{ex.Message}",
                    "保存エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return;
            }

            // 画面上の並び順を更新
            for (int i = 0; i < siblings.Count; i++)
            {
                siblings[i].SortOrder = i;
            }

            // 一覧を再表示
            _viewModel.TodosView.Refresh();

            e.Handled = true;
        }

        // ドロップ先のタスクを強調表示
        private void SetTaskDropTargetHighlight(ListBoxItem? item)
        {
            // 同じタスクなら何もしない
            if (_taskDropTargetItem == item)
            {
                return;
            }

            // 前の強調表示を解除
            ClearTaskDropTargetHighlight();

            if (item == null)
            {
                return;
            }

            // タスクの外側のBorderを取得
            Border? border = FindTaskItemBorder(item);

            if (border == null)
            {
                return;
            }

            _taskDropTargetItem = item;
            _taskDropTargetBorder = border;

            // 背景を青色にする
            border.Background =
                new SolidColorBrush(Color.FromRgb(219, 234, 254));

            // 枠線を青色にする
            border.BorderBrush =
                new SolidColorBrush(Color.FromRgb(37, 99, 235));

            // 枠線を太くする
            border.BorderThickness = new Thickness(2);
        }

        // タスクの外側のBorderを探す
        private Border? FindTaskItemBorder(DependencyObject parent)
        {
            if (parent is Border border &&
                border.Name == "TaskItemBorder")
            {
                return border;
            }

            for (int i = 0;
                 i < VisualTreeHelper.GetChildrenCount(parent);
                 i++)
            {
                DependencyObject child =
                    VisualTreeHelper.GetChild(parent, i);

                Border? result = FindTaskItemBorder(child);

                if (result != null)
                {
                    return result;
                }
            }

            return null;
        }

        // ドロップ先の強調表示を解除
        private void ClearTaskDropTargetHighlight()
        {
            if (_taskDropTargetBorder != null)
            {
                _taskDropTargetBorder.ClearValue(
                    Border.BackgroundProperty);

                _taskDropTargetBorder.ClearValue(
                    Border.BorderBrushProperty);

                _taskDropTargetBorder.ClearValue(
                    Border.BorderThicknessProperty);

                _taskDropTargetBorder = null;
            }

            _taskDropTargetItem = null;
        }


        // タグ管理画面でマウスを移動したとき
        private void TagManagementListBox_PreviewMouseMove(
            object sender,
            MouseEventArgs e)
        {
            // ListBoxを取得
            if (sender is not ListBox listBox)
            {
                return;
            }

            // ドラッグ対象がない場合は何もしない
            if (_tagDragCandidate == null)
            {
                return;
            }

            // 左ボタンが押されていない場合は何もしない
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            // すでにドラッグが始まっている場合は何もしない
            if (_tagDragStarted)
            {
                return;
            }

            // 現在のマウス位置
            Point currentPosition = e.GetPosition(listBox);

            // マウスの移動距離を確認
            double horizontalMove = Math.Abs(
                currentPosition.X - _tagDragStartPoint.X);

            double verticalMove = Math.Abs(
                currentPosition.Y - _tagDragStartPoint.Y);

            // 一定距離を移動するまではドラッグしない
            if (horizontalMove < SystemParameters.MinimumHorizontalDragDistance &&
                verticalMove < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            // ドラッグ開始
            _tagDragStarted = true;

            // タグをドラッグデータとして渡す
            DragDrop.DoDragDrop(
                listBox,
                _tagDragCandidate,
                DragDropEffects.Move);
        }

        // タグ管理画面でマウスを離したとき
        private void TagManagementListBox_PreviewMouseLeftButtonUp(
            object sender,
            MouseButtonEventArgs e)
        {
            // ListBoxを取得
            if (sender is not ListBox listBox)
            {
                return;
            }

            // ドラッグ後なら絞り込み解除を行わない
            if (_tagDragStarted)
            {
                ResetTagDragState();
                return;
            }

            // 選択済みタグをクリックした場合
            if (_tagWasSelectedOnMouseDown &&
                _tagDragCandidateItem != null)
            {
                // マウスを離した場所の項目を取得
                ListBoxItem? releasedItem =
                    GetTagListBoxItem(
                        e.OriginalSource as DependencyObject,
                        listBox);

                // 同じタグ上でマウスを離した場合だけ解除
                if (releasedItem == _tagDragCandidateItem)
                {
                    e.Handled = true;

                    releasedItem.IsSelected = false;

                    listBox.SelectedItem = null;

                    // タグの絞り込みを解除
                    _viewModel.SelectedTagId = 0;
                }
            }

            // ドラッグ情報を初期化
            ResetTagDragState();
        }

        // マウス位置からListBoxItemを取得
        private static ListBoxItem? GetTagListBoxItem(
            DependencyObject? current,
            ListBox listBox)
        {
            while (current != null && current != listBox)
            {
                if (current is ListBoxItem item)
                {
                    return item;
                }

                current = VisualTreeHelper.GetParent(current);
            }

            return null;
        }

        // ドラッグ情報を初期状態に戻す
        private void ResetTagDragState()
        {
            _tagDragCandidate = null;

            _tagDragCandidateItem = null;

            _tagDragStarted = false;

            _tagWasSelectedOnMouseDown = false;
        }

        // タグをドラッグしているとき
        private void TagManagementListBox_DragOver(
            object sender,
            DragEventArgs e)
        {
            // タグ以外のデータは受け付けない
            if (e.Data.GetDataPresent(typeof(Tag)))
            {
                e.Effects = DragDropEffects.Move;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        // タグをドロップしたとき
        private void TagManagementListBox_Drop(
            object sender,
            DragEventArgs e)
        {
            // ListBoxを取得
            if (sender is not ListBox listBox)
            {
                return;
            }

            // ドラッグされたタグを取得
            if (e.Data.GetData(typeof(Tag)) is not Tag draggedTag)
            {
                return;
            }

            // 現在のタグ一覧を取得
            List<Tag> currentTags =
                _viewModel.AvailableTags.ToList();

            // 移動元の位置を取得
            int oldIndex = currentTags.FindIndex(
                tag => tag.Id == draggedTag.Id);

            if (oldIndex < 0)
            {
                return;
            }

            // ドロップ先の項目を取得
            ListBoxItem? targetItem =
                GetTagListBoxItem(
                    e.OriginalSource as DependencyObject,
                    listBox);

            int newIndex;

            // タグの上にドロップした場合
            if (targetItem?.DataContext is Tag targetTag)
            {
                int targetIndex = currentTags.FindIndex(
                    tag => tag.Id == targetTag.Id);

                // ドロップ先が見つからない場合
                if (targetIndex < 0)
                {
                    return;
                }

                // タグの中央より右側なら後ろに配置
                Point dropPosition = e.GetPosition(targetItem);

                bool insertAfter =
                    dropPosition.X >= targetItem.ActualWidth / 2;

                newIndex = targetIndex + (insertAfter ? 1 : 0);
            }
            else
            {
                // タグのない場所なら最後に配置
                newIndex = currentTags.Count;
            }

            // 移動元を取り除いた後の位置に調整
            if (oldIndex < newIndex)
            {
                newIndex--;
            }

            // 配列の範囲内に調整
            newIndex = Math.Clamp(
                newIndex,
                0,
                currentTags.Count - 1);

            // 同じ位置なら何もしない
            if (oldIndex == newIndex)
            {
                e.Handled = true;
                return;
            }

            // 新しい並び順を作成
            List<Tag> reorderedTags = currentTags.ToList();

            Tag movedTag = reorderedTags[oldIndex];

            reorderedTags.RemoveAt(oldIndex);

            reorderedTags.Insert(newIndex, movedTag);

            try
            {
                // データベースに保存
                _repository.UpdateTagSortOrders(reorderedTags);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"タグの並び替えに失敗しました。\n{ex.Message}",
                    "並び替えエラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                e.Handled = true;
                return;
            }

            // タグ管理画面の順番を変更
            _viewModel.AvailableTags.Move(
                oldIndex,
                newIndex);

            // 新しい順番をタグに反映
            for (int i = 0; i < _viewModel.AvailableTags.Count; i++)
            {
                _viewModel.AvailableTags[i].SortOrder = i;
            }

            // 絞り込み用タグ一覧も並び替える
            int oldFilterIndex =
                _viewModel.TagFilters.ToList().FindIndex(
                    tag => tag.Id == draggedTag.Id);

            if (oldFilterIndex >= 0)
            {
                _viewModel.TagFilters.Move(
                    oldFilterIndex,
                    newIndex + 1);
            }

            // タスクに登録済みのタグにも新しい順番を反映
            Dictionary<int, int> sortOrderByTagId =
                reorderedTags
                    .Select((tag, index) => new
                    {
                        tag.Id,
                        SortOrder = index
                    })
                    .ToDictionary(
                        item => item.Id,
                        item => item.SortOrder);

            foreach (TodoItem todo in _viewModel.Todos)
            {
                // タスク側のタグに新しい順番を設定
                foreach (Tag tag in todo.Tags)
                {
                    if (sortOrderByTagId.TryGetValue(
                        tag.Id,
                        out int sortOrder))
                    {
                        tag.SortOrder = sortOrder;
                    }
                }

                // タスク側のタグを並び替える
                List<Tag> orderedTags = todo.Tags
                    .OrderBy(tag => tag.SortOrder)
                    .ThenBy(tag => tag.Id)
                    .ToList();

                for (int i = 0; i < orderedTags.Count; i++)
                {
                    int currentIndex =
                        todo.Tags.IndexOf(orderedTags[i]);

                    if (currentIndex != i)
                    {
                        todo.Tags.Move(currentIndex, i);
                    }
                }
            }

            e.Handled = true;
        }


        // リスト上でマウスを移動したとき
        private void TodoListSelectionListBox_PreviewMouseMove(
            object sender,
            MouseEventArgs e)
        {
            // ListBoxを取得
            if (sender is not ListBox listBox)
            {
                return;
            }

            // ドラッグ対象がない場合
            if (_listDragCandidate == null)
            {
                return;
            }

            // 左ボタンが押されていない場合
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            // すでにドラッグ中の場合
            if (_listDragStarted)
            {
                return;
            }

            // 現在のマウス位置
            Point currentPosition = e.GetPosition(listBox);

            // 移動距離
            double horizontalMove = Math.Abs(
                currentPosition.X - _listDragStartPoint.X);

            double verticalMove = Math.Abs(
                currentPosition.Y - _listDragStartPoint.Y);

            // 一定距離まではドラッグしない
            if (horizontalMove < SystemParameters.MinimumHorizontalDragDistance &&
                verticalMove < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            // ドラッグ開始
            _listDragStarted = true;

            // リストをドラッグデータとして渡す
            DragDrop.DoDragDrop(
                listBox,
                _listDragCandidate,
                DragDropEffects.Move);

            // ドラッグ情報を初期化
            ResetTodoListDragState();
        }

        // リスト上でマウスを離したとき
        private void TodoListSelectionListBox_PreviewMouseLeftButtonUp(
            object sender,
            MouseButtonEventArgs e)
        {
            // ListBoxを取得
            if (sender is not ListBox listBox)
            {
                return;
            }

            // ドラッグ後なら選択解除を行わない
            if (_listDragStarted)
            {
                ResetTodoListDragState();
                return;
            }

            // 選択済みのリストをクリックした場合
            if (_listWasSelectedOnMouseDown &&
                _listDragCandidateItem != null)
            {
                // マウスを離した場所の項目を取得
                ListBoxItem? releasedItem =
                    GetTodoListBoxItem(
                        e.OriginalSource as DependencyObject,
                        listBox);

                // 同じリスト上で離した場合だけ選択解除
                if (releasedItem == _listDragCandidateItem)
                {
                    e.Handled = true;

                    releasedItem.IsSelected = false;

                    listBox.SelectedItem = null;
                }
            }

            // ドラッグ情報を初期化
            ResetTodoListDragState();
        }

        // マウス位置からListBoxItemを取得
        private static ListBoxItem? GetTodoListBoxItem(
            DependencyObject? current,
            ListBox listBox)
        {
            while (current != null && current != listBox)
            {
                if (current is ListBoxItem item)
                {
                    return item;
                }

                current = VisualTreeHelper.GetParent(current);
            }

            return null;
        }

        // リストのドラッグ情報を初期状態に戻す
        private void ResetTodoListDragState()
        {
            _listDragCandidate = null;

            _listDragCandidateItem = null;

            _listDragStarted = false;

            _listWasSelectedOnMouseDown = false;
        }

        // リストをドラッグしているとき
        private void TodoListSelectionListBox_DragOver(
            object sender,
            DragEventArgs e)
        {
            // リスト以外のデータは受け付けない
            if (e.Data.GetDataPresent(typeof(TodoList)))
            {
                e.Effects = DragDropEffects.Move;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        // リストをドロップしたとき
        private void TodoListSelectionListBox_Drop(
            object sender,
            DragEventArgs e)
        {
            // ListBoxを取得
            if (sender is not ListBox listBox)
            {
                return;
            }

            // ドラッグされたリストを取得
            if (e.Data.GetData(typeof(TodoList))
                is not TodoList draggedList)
            {
                return;
            }

            // 現在のリスト一覧を取得
            List<TodoList> currentLists =
                _viewModel.TodoLists.ToList();

            // 移動元の位置
            int oldIndex = currentLists.FindIndex(
                list => list.Id == draggedList.Id);

            if (oldIndex < 0)
            {
                return;
            }

            // ドロップ先の項目を取得
            ListBoxItem? targetItem =
                GetTodoListBoxItem(
                    e.OriginalSource as DependencyObject,
                    listBox);

            int newIndex;

            // リストの上にドロップした場合
            if (targetItem?.DataContext is TodoList targetList)
            {
                int targetIndex = currentLists.FindIndex(
                    list => list.Id == targetList.Id);

                if (targetIndex < 0)
                {
                    return;
                }

                // リストの中央より下側なら後ろに配置
                Point dropPosition = e.GetPosition(targetItem);

                bool insertAfter =
                    dropPosition.Y >= targetItem.ActualHeight / 2;

                newIndex = targetIndex + (insertAfter ? 1 : 0);
            }
            else
            {
                // リストのない場所なら最後に配置
                newIndex = currentLists.Count;
            }

            // 移動元を除いた位置に調整
            if (oldIndex < newIndex)
            {
                newIndex--;
            }

            // 範囲内に調整
            newIndex = Math.Clamp(
                newIndex,
                0,
                currentLists.Count - 1);

            // 同じ位置なら終了
            if (oldIndex == newIndex)
            {
                e.Handled = true;
                return;
            }

            // 新しい並び順を作成
            List<TodoList> reorderedLists =
                currentLists.ToList();

            TodoList movedList = reorderedLists[oldIndex];

            reorderedLists.RemoveAt(oldIndex);

            reorderedLists.Insert(newIndex, movedList);

            try
            {
                // データベースに保存
                _repository.UpdateTodoListSortOrders(
                    reorderedLists);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"リストの並び替えに失敗しました。\n{ex.Message}",
                    "並び替えエラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                e.Handled = true;
                return;
            }

            // リスト一覧の表示順を変更
            _viewModel.TodoLists.Move(
                oldIndex,
                newIndex);

            // 新しい順番を反映
            for (int i = 0; i < _viewModel.TodoLists.Count; i++)
            {
                _viewModel.TodoLists[i].SortOrder = i;
            }

            e.Handled = true;
        }


    }
}