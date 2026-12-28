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
    public partial class MainWindow : Window
    {
// 初期設定関係
        // repository(DBの操作)の接続用
        private readonly TodoRepository _repository = new();

        // manager(タスクの操作)の接続用
        private readonly TodoManager _manager = new();

        // ViewModel(タスクの表示)の接続用
        private readonly TodoListViewModel _viewModel;

        // ドラッグ＆ドロップ処理
        private readonly DragDropController _dragDropController;


        // 編集対象タスクの保存用
        private TodoItem? _editingTodo;

        // 削除対象タスクの保存用
        private TodoItem? _deletingTodo;

        // 追加先となる親タスクの保存用
        private TodoItem? _subtaskParent;

        // 編集対象タグIDの保存用
        private int? _editingTagId;

        // 編集対象リストIDの保存用
        private int? _editingTodoListId;

        // すべて削除する対象リストの保存用
        private int? _deletingAllTasksListId;
        private string? _deletingAllTasksListName;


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

            // 通常時の画像を設定
            SetBubbleIcon("ウナ仮1.png");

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

            // ドラッグ＆ドロップ処理を初期化
            _dragDropController = new DragDropController(
                TaskListBox,
                TagManagementListBox,
                TodoListSelectionListBox,
                _viewModel,
                _repository);

            // 期限切れ状態の定期更新を開始
            _overdueTimer.Tick += OverdueTimer_Tick;
            _overdueTimer.Start();

            // ウィンドウを閉じたらタイマーを停止
            Closed += (_, _) => _overdueTimer.Stop();
        }


// 以下、イベント
    // 追加関係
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

    // 削除関係 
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

// その他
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

        // ポップアップが開いたとき
        private void DueTimePickerPopup_Opened(
            object? sender,
            EventArgs e)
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


// ふきだし関連
        // ふきだしに入力フォームを表示する
        private void ShowTaskInputPanel()
        {
            // 入力画面用の画像に変更
            SetBubbleIcon("ウナ仮2.png");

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

        // ふきだしの表示を元に戻す
        private void ShowInputPanelGuide(
            string header = "",
            string body = "",
            string imageFileName = "ウナ仮1.png")
        {
            // 画像を切り替える
            SetBubbleIcon(imageFileName);

            // 入力フォームを非表示
            TaskInputPanel.Visibility = Visibility.Collapsed;

            // バックアップ用ボタンを非表示
            OpenBackupFolderButton.Visibility = Visibility.Collapsed;
            OpenBackupFolderButton.Tag = null;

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
            // バックアップ用ボタンを非表示
            OpenBackupFolderButton.Visibility = Visibility.Collapsed;
            OpenBackupFolderButton.Tag = null;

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

            // 操作結果の報告用画像に変更
            SetBubbleIcon("ウナ仮3.png");
        }

        // ViewModelの表示状態が変更されたとき
        private void ViewModel_PropertyChanged(
            object? sender,
            PropertyChangedEventArgs e)
        {
            // 選択リストの変更以外は無視
            if (e.PropertyName != nameof(TodoListViewModel.SelectedListId))
            {
                return;
            }

            // 削除確認画面が表示されている場合は優先する
            if (BubbleDeleteConfirmationPanel.Visibility
                == Visibility.Visible)
            {
                return;
            }

            // 吹き出しの説明が表示されている場合だけ更新する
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

        // ふきだしの画像を切り替える
        private void SetBubbleIcon(string imageFileName)
        {
            // 画像の読み込み先を指定
            Uri imageUri = new Uri(
                $"pack://application:,,,/Assets/{imageFileName}",
                UriKind.Absolute);

            // 画像を設定
            BubbleIconRectangle.Fill = new ImageBrush
            {
                ImageSource = new BitmapImage(imageUri),
                Stretch = Stretch.UniformToFill
            };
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

                // 保存フォルダーのパスを設定
                string backupDirectory =
                    Path.GetDirectoryName(backupPath)!;

                // ボタンに保存先を記憶
                OpenBackupFolderButton.Tag = backupDirectory;

                // 吹き出しが表示されている場合だけボタンを表示
                if (InputPanelGuidePanel.Visibility == Visibility.Visible)
                {
                    OpenBackupFolderButton.Visibility = Visibility.Visible;
                }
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

                // タグ一覧を再読み込み
                _viewModel.LoadTags(_repository);

                // リスト一覧を再読み込み
                _manager.LoadTodoListsFromDatabase(_repository);

                // 検索・絞り込みを初期状態に戻す
                _viewModel.SearchText = "";
                _viewModel.FilterMode = 0;
                _viewModel.SelectedTagId = 0;
                _viewModel.SelectedListId = null;

                // 一覧を更新
                _viewModel.TodosView.Refresh();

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

        // 【保存フォルダーを開くボタン】がクリックされたとき
        private void OpenBackupFolderButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 保存先のフォルダーを取得
            if (sender is not Button button ||
                button.Tag is not string folderPath ||
                !Directory.Exists(folderPath))
            {
                MessageBox.Show(
                    "保存先フォルダーが見つかりません。");

                return;
            }

            try
            {
                // エクスプローラーでフォルダーを開く
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = folderPath,
                        UseShellExecute = true
                    });
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"フォルダーを開けませんでした。\n\n詳細：\n{ex.Message}",
                    "フォルダーを開く際のエラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


// リスト関連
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
    }
}