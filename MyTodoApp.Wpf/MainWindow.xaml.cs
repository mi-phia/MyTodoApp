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

    }
}