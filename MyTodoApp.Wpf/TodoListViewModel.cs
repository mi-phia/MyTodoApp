using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Data;
using System.Collections;
using System.Linq;
using MyTodoApp;
using System;
using System.Windows;
using System.Windows.Threading;

namespace MyTodoApp.Wpf
{
    public class TodoListViewModel : INotifyPropertyChanged
    {
        // 表示専用のタスク一覧
        public ObservableCollection<TodoItem> Todos { get; }

        // 検索用の一覧
        public ListCollectionView TodosView { get; }

        // 選択できるタグ
        public ObservableCollection<Tag> AvailableTags { get; }
            = new();

        // 絞り込み用のタグ
        public ObservableCollection<Tag> TagFilters { get; }
            = new();

        // 選択できるリスト
        public ObservableCollection<TodoList> TodoLists { get; }


    // コンストラクター
        public TodoListViewModel(
            TodoManager manager,
            TodoRepository repository)
        {
            // 表示用のタスク一覧を取得
            Todos = manager.Todos;

            // リスト一覧を取得
            TodoLists = manager.TodoLists;

            // データベースからリスト一覧を読み込む
            manager.LoadTodoListsFromDatabase(repository);

            // 表示・検索・並び替えに対応できる型に変更
            TodosView = (ListCollectionView)
                CollectionViewSource.GetDefaultView(Todos);

            // 検索メソッドを設定
            TodosView.Filter = FilterTodos;

            // 初期状態でも親子の順番を維持
            ApplySort();

            // タグ一覧を取得
            LoadTags(repository);

            // 監視処理を追加
            PlusPropertyChanged();
        }

    // 監視処理の追加一覧
        private void PlusPropertyChanged()
        {
            // リスト名の変更を監視
            foreach (TodoList todoList in TodoLists)
            {
                todoList.PropertyChanged += (sender, e) =>
                {
                    if (e.PropertyName == nameof(TodoList.Name) &&
                        SelectedListId == todoList.Id)
                    {
                        OnPropertyChanged(nameof(CurrentListName));
                    }
                };
            }

            // 登録済みリストの名前変更を監視
            foreach (TodoList todoList in TodoLists)
            {
                todoList.PropertyChanged += TodoList_PropertyChanged;
            }

            // リストの追加・削除を監視
            TodoLists.CollectionChanged += (sender, e) =>
            {
                if (e.NewItems != null)
                {
                    foreach (TodoList todoList in e.NewItems)
                    {
                        todoList.PropertyChanged += TodoList_PropertyChanged;
                    }
                }

                if (e.OldItems != null)
                {
                    foreach (TodoList todoList in e.OldItems)
                    {
                        todoList.PropertyChanged -= TodoList_PropertyChanged;
                    }
                }
            };

            // 登録済みタスクの状態変更を監視
            foreach (TodoItem todo in Todos)
            {
                todo.PropertyChanged += TodoItem_PropertyChanged;
            }

            // タスクの追加・削除を監視
            Todos.CollectionChanged += (sender, e) =>
            {
                // 新しく追加されたタスク
                if (e.NewItems != null)
                {
                    foreach (TodoItem todo in e.NewItems)
                    {
                        todo.PropertyChanged += TodoItem_PropertyChanged;
                    }
                }

                // 削除されたタスク
                if (e.OldItems != null)
                {
                    foreach (TodoItem todo in e.OldItems)
                    {
                        todo.PropertyChanged -= TodoItem_PropertyChanged;
                    }
                }

                OnPropertyChanged(nameof(FilteredCount));
                OnPropertyChanged(nameof(CurrentListTotalCount));
                OnPropertyChanged(nameof(ArchivedTodoCount));
                OnPropertyChanged(nameof(CurrentListCompletionState));
            };
        }


// 検索関連
        // 検索・絞り込み後のタスク件数
        public int FilteredCount =>
            TodosView.Cast<TodoItem>().Count();

    // 検索用の文字列
        private string _searchText = "";

        public string SearchText 
        {
            get => _searchText;
            set
            {
                if (_searchText == value) return;

                _searchText = value;

                // 検索欄の変更を通知
                OnPropertyChanged();

                // 検索結果の画面を更新
                TodosView.Refresh();
                
                // 検索件数の変更を通知
                OnPropertyChanged(nameof(FilteredCount));
            }
        }

    // 絞り込み条件
        private int _filterMode = 0;

        public int FilterMode
        {
            get => _filterMode;
            set
            {
                if(_filterMode == value) return;

                _filterMode = value;

                OnPropertyChanged();

                TodosView.Refresh();

                OnPropertyChanged(nameof(FilteredCount));
            }
        }

    // 並び替え条件
        private int _sortMode = 0;

        public int SortMode
        {
            get => _sortMode;
            set
            {
                if (_sortMode == value) return;

                _sortMode = value;

                OnPropertyChanged();

                // 期限順・優先度順ボタンの状態を更新
                OnPropertyChanged(nameof(IsDueDateSort));
                OnPropertyChanged(nameof(IsPrioritySort));

                // 並び替えメソッドの呼び出し
                ApplySort();
            }
        }

        // 期限順ボタンの選択状態
        public bool IsDueDateSort
        {
            get => SortMode == 1;

            set
            {
                if (value)
                {
                    SortMode = 1;
                }
                else if (SortMode == 1)
                {
                    SortMode = 0;
                }
            }
        }

        // 優先度順ボタンの選択状態
        public bool IsPrioritySort
        {
            get => SortMode == 2;

            set
            {
                if (value)
                {
                    SortMode = 2;
                }
                else if (SortMode == 2)
                {
                    SortMode = 0;
                }
            }
        }


// 以下、処理メソッド
        // 検索・絞り込み処理
        private bool FilterTodos(object item)
        {
            if (item is not TodoItem todo)
            {
                return false;
            }

            // 表示モードによって対象を切り替える
            if (ShowArchivedOnly)
            {
                // アーカイブモードでは保管済みタスクだけ表示
                if (!todo.IsArchived)
                {
                    return false;
                }
            }
            else
            {
                // 通常モードではアーカイブ済みを除外
                if (todo.IsArchived ||
                    todo.ListId != SelectedListId)
                {
                    return false;
                }
            }

            // 選択中のリストに所属していないタスクは非表示
            if (todo.ListId != SelectedListId)
            {
                return false;
            }

            // サブタスクの場合、親が折りたたまれていたら非表示
            if (todo.ParentId.HasValue)
            {
                TodoItem? parent = Todos.FirstOrDefault(
                    item => item.Id == todo.ParentId.Value);

                if (parent != null && !parent.IsExpanded)
                {
                    return false;
                }
            }

            // アーカイブでは通常の絞り込みを適用しない
            if (ShowArchivedOnly)
            {
                return true;
            }

            // 自分自身が条件に一致した場合
            if (MatchesFilters(todo))
            {
                return true;
            }

            // 親タスクの場合、子タスクが条件に一致するか確認
            if (todo.ParentId == null)
            {
                return Todos.Any(child =>
                    child.ParentId == todo.Id &&
                    !child.IsArchived &&
                    MatchesFilters(child));
            }

            return false;
        }

    // 検索・絞り込み条件の確認
        private bool MatchesFilters(TodoItem todo)
        {
            // キーワード検索
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                bool matchesKeyword = todo.Title.Contains(
                    SearchText.Trim(),
                    StringComparison.CurrentCultureIgnoreCase);

                if (!matchesKeyword)
                {
                    return false;
                }
            }

            // 完了状態による絞り込み
            bool matchesStatus = FilterMode switch
            {
                0 => true,

                1 => !todo.IsCompleted,

                2 => todo.IsCompleted,

                3 => todo.IsOverdue,

                _ => true
            };

            if (!matchesStatus)
            {
                return false;
            }

            // お気に入りによる絞り込み
            if (ShowFavoritesOnly && !todo.IsFavorite)
            {
                return false;
            }

            // タグによる絞り込み
            return SelectedTagId == 0 ||
                todo.Tags.Any(tag => tag.Id == SelectedTagId);
        }

    // 並び替え処理
        private void ApplySort()
        {
            // 親子関係を維持する並び替え
            TodosView.CustomSort = new TodoComparer(this);

            TodosView.Refresh();
        }

    // タスクの比較
        private int CompareTodos(TodoItem a, TodoItem b)
        {
            TodoItem parentA = GetRootTodo(a);
            TodoItem parentB = GetRootTodo(b);

            // 同じ親を持つタスクの場合
            if (parentA.Id == parentB.Id)
            {
                bool aIsParent = a.Id == parentA.Id;
                bool bIsParent = b.Id == parentB.Id;

                // 親を子より先に表示
                if (aIsParent != bIsParent)
                {
                    return aIsParent ? -1 : 1;
                }

                // 子タスク同士の並び替え
                if (SortMode == 3)
                {
                    // 子タスク同士は手動順で比較
                    int sortResult =
                        a.SortOrder.CompareTo(b.SortOrder);

                    // 同じ順番ならID順にする
                    return sortResult != 0
                        ? sortResult
                        : a.Id.CompareTo(b.Id);
                }

                // それ以外は追加順
                return a.Id.CompareTo(b.Id);
            }

            int result = 0;

            // 親タスクを基準に並び替える
            switch (SortMode)
            {
                // 登録順
                case 0:
                    result = 0;
                    break;

                // 期限が近い順
                case 1:
                    result = CompareDueDateAndTime(
                        parentA.DueDate,
                        parentA.DueTime,
                        parentB.DueDate,
                        parentB.DueTime);
                    break;

                // 優先度が高い順
                case 2:
                    result = parentB.Priority.CompareTo(
                        parentA.Priority);
                    break;

                // 手動順
                case 3:
                    result = parentA.SortOrder.CompareTo(
                        parentB.SortOrder);
                    break;
            }

            // 同じ条件なら親タスクのID順
            return result != 0
                ? result
                : parentA.Id.CompareTo(parentB.Id);
        }

    // 期限（日付・時刻）の比較
        private static int CompareDueDateAndTime(
            DateTime? dateA,
            TimeOnly? timeA,
            DateTime? dateB,
            TimeOnly? timeB)
        {
            // 両方とも日付が未設定の場合
            if (!dateA.HasValue && !dateB.HasValue)
            {
                return CompareDueTimes(timeA, timeB);
            }

            // 日付が未設定なら最後にする
            if (!dateA.HasValue)
            {
                return 1;
            }

            if (!dateB.HasValue)
            {
                return -1;
            }

            // まず年月日を比較
            int dateResult = DateTime.Compare(
                dateA.Value.Date,
                dateB.Value.Date);

            // 日付が違う場合は、その結果を返す
            if (dateResult != 0)
            {
                return dateResult;
            }

            // 同じ日付なら時刻を比較
            return CompareDueTimes(timeA, timeB);
        }

    // 時刻の比較
        private static int CompareDueTimes(
            TimeOnly? a,
            TimeOnly? b)
        {
            // 両方とも時刻が未設定
            if (!a.HasValue && !b.HasValue)
            {
                return 0;
            }

            // 時刻が未設定なら最後にする
            if (!a.HasValue)
            {
                return 1;
            }

            if (!b.HasValue)
            {
                return -1;
            }

            // 時刻が早い方を先にする
            return a.Value.CompareTo(b.Value);
        }

    // 親子関係を維持する比較クラス
        private sealed class TodoComparer : IComparer
        {
            private readonly TodoListViewModel _viewModel;

            public TodoComparer(TodoListViewModel viewModel)
            {
                _viewModel = viewModel;
            }

            public int Compare(object? x, object? y)
            {
                if (x is not TodoItem a ||
                    y is not TodoItem b)
                {
                    return 0;
                }

                return _viewModel.CompareTodos(a, b);
            }
        }

    // 親タスクを取得
        private TodoItem GetRootTodo(TodoItem todo)
        {
            if (!todo.ParentId.HasValue)
            {
                return todo;
            }

            return Todos.FirstOrDefault(
                item => item.Id == todo.ParentId.Value) ?? todo;
        }


// タグ関連
    // 選択中のタグID
        private int _selectedTagId = 0;

        public int SelectedTagId
        {
            get => _selectedTagId;

            set
            {
                if (_selectedTagId == value) return;

                _selectedTagId = value;

                OnPropertyChanged();

                // 絞り込み結果を更新
                TodosView.Refresh();

                OnPropertyChanged(nameof(FilteredCount));
            }
        }

    // タグ一覧を読み込む
        public void LoadTags(TodoRepository repository)
        {
            // 既存の一覧をクリア
            AvailableTags.Clear();
            TagFilters.Clear();

            // 絞り込み用の「すべて」を追加
            TagFilters.Add(new Tag
            {
                Id = 0,
                Name = "すべて"
            });

            // DBからタグを取得
            List<Tag> tags = repository.GetAllTags();

            foreach (Tag tag in tags)
            {
                AvailableTags.Add(tag);
                TagFilters.Add(tag);
            }
        }


// リスト関連
    // 現在表示している一覧の総件数
        public int CurrentListTotalCount =>
            ShowArchivedOnly
                ? Todos.Count(todo => todo.IsArchived)
                : Todos.Count(todo =>
                    todo.ListId == SelectedListId &&
                    !todo.IsArchived);

    // アーカイブに保管されているタスクの総件数
        public int ArchivedTodoCount =>
            Todos.Count(todo => todo.IsArchived);

    // 選択中のリストID
        private int? _selectedListId = null;

        public int? SelectedListId
        {
            get => _selectedListId;

            set
            {
                if (_selectedListId == value) return;

                _selectedListId = value;

                // リストを選択したらアーカイブ表示を解除
                if (ShowArchivedOnly)
                {
                    ShowArchivedOnly = false;
                }

                OnPropertyChanged();

                // 見出しを更新
                OnPropertyChanged(nameof(CurrentListName));
                OnPropertyChanged(nameof(CurrentListEmoji));

                // リスト内の総件数を更新
                OnPropertyChanged(nameof(CurrentListTotalCount));

                // リスト全体の完了状態を更新
                OnPropertyChanged(nameof(CurrentListCompletionState));

                // 表示を更新
                TodosView.Refresh();

                // 表示件数を更新
                OnPropertyChanged(nameof(FilteredCount));
            }
        }

    // 現在表示しているリストの名前
        public string CurrentListName
        {
            get
            {
                if (ShowArchivedOnly)
                {
                    return "アーカイブ";
                }

                if (!SelectedListId.HasValue)
                {
                    return "タスク一覧";
                }

                TodoList? selectedList = TodoLists.FirstOrDefault(
                    list => list.Id == SelectedListId.Value);

                return selectedList?.Name ?? "タスク一覧";
            }
        }

    // リスト名・絵文字の変更を検知
        private void TodoList_PropertyChanged(
            object? sender,
            PropertyChangedEventArgs e)
        {
            // 選択中のリストか確認
            if (sender is not TodoList todoList ||
                SelectedListId != todoList.Id)
            {
                return;
            }

            // リスト名が変更された場合
            if (e.PropertyName == nameof(TodoList.Name))
            {
                OnPropertyChanged(nameof(CurrentListName));
            }

            // 絵文字が変更された場合
            if (e.PropertyName == nameof(TodoList.Emoji))
            {
                OnPropertyChanged(nameof(CurrentListEmoji));
            }
        }

    // 現在表示しているリストの絵文字
        public string CurrentListEmoji
        {
            get
            {
                if (ShowArchivedOnly)
                {
                    return "";
                }

                if (!SelectedListId.HasValue)
                {
                    return "";
                }

                TodoList? selectedList = TodoLists.FirstOrDefault(
                    list => list.Id == SelectedListId.Value);

                return selectedList?.Emoji ?? "";
            }
        }

    // 現在のリストの件数を更新
        public void RefreshCurrentListTotalCount()
        {
            OnPropertyChanged(nameof(CurrentListTotalCount));

            OnPropertyChanged(nameof(FilteredCount));
        }

    // タスクのプロパティ変更を検知
        private void TodoItem_PropertyChanged(
            object? sender,
            PropertyChangedEventArgs e)
        {
            // タスクを取得
            if (sender is not TodoItem todo)
            {
                return;
            }

            // 期限切れ状態が変更された場合
            if (e.PropertyName == nameof(TodoItem.IsOverdue))
            {
                // 更新が既に予約されている場合は重複させない
                if (!_overdueRefreshPending)
                {
                    _overdueRefreshPending = true;

                    // 現在のクリック処理が終わってから一覧を更新
                    Application.Current.Dispatcher.BeginInvoke(
                        DispatcherPriority.Background,
                        new Action(() =>
                        {
                            _overdueRefreshPending = false;

                            TodosView.Refresh();

                            OnPropertyChanged(nameof(FilteredCount));
                        }));
                }
            }

            // 完了状態が変更された場合
            if (e.PropertyName == nameof(TodoItem.IsCompleted) &&
                todo.ListId == SelectedListId)
            {
                OnPropertyChanged(nameof(CurrentListCompletionState));
            }

            // 所属リストが変更された場合
            if (e.PropertyName == nameof(TodoItem.ListId))
            {
                OnPropertyChanged(nameof(CurrentListCompletionState));
            }

            // アーカイブ状態が変更された場合
            if (e.PropertyName == nameof(TodoItem.IsArchived))
            {
                // タスク一覧を更新
                TodosView.Refresh();

                // 表示件数を更新
                OnPropertyChanged(nameof(FilteredCount));
                OnPropertyChanged(nameof(CurrentListTotalCount));
                OnPropertyChanged(nameof(ArchivedTodoCount));

                // 全体チェックボックスを更新
                OnPropertyChanged(nameof(CurrentListCompletionState));
            }
        }

    // 現在のリスト全体の完了状態
        public bool CurrentListCompletionState
        {
            get
            {
                // リストが選択されていない場合
                if (!SelectedListId.HasValue)
                {
                    return false;
                }

                // 現在のリストに所属するタスクを取得
                var listTodos = Todos
                    .Where(todo =>
                        todo.ListId == SelectedListId.Value &&
                        !todo.IsArchived)
                    .ToList();

                // タスクが存在しない場合
                if (listTodos.Count == 0)
                {
                    return false;
                }

                // 全タスクが完了している場合だけtrue
                return listTodos.All(todo => todo.IsCompleted);
            }
        }

    // アーカイブを表示しているか
        private bool _showArchivedOnly = false;

        public bool ShowArchivedOnly
        {
            get => _showArchivedOnly;
            set
            {
                if (_showArchivedOnly == value) return;

                _showArchivedOnly = value;

                OnPropertyChanged();

                // 見出しを更新
                OnPropertyChanged(nameof(CurrentListName));
                OnPropertyChanged(nameof(CurrentListEmoji));

                // 件数を更新
                OnPropertyChanged(nameof(CurrentListTotalCount));
                OnPropertyChanged(nameof(CurrentListCompletionState));

                // 一覧を更新
                TodosView.Refresh();

                OnPropertyChanged(nameof(FilteredCount));
            }
        }


// その他まとめ
    // サブタスクの表示を切り替える
        public void ToggleSubtasks(TodoItem parent)
        {
            // 子タスクが存在しない場合は何もしない
            if (!parent.HasChildren)
            {
                return;
            }

            // 展開状態を反転
            parent.IsExpanded = !parent.IsExpanded;

            // 表示を更新
            TodosView.Refresh();

            // 表示件数を更新
            OnPropertyChanged(nameof(FilteredCount));
        }

    // お気に入りによる絞り込み
        private bool _showFavoritesOnly = false;

        public bool ShowFavoritesOnly
        {
            get => _showFavoritesOnly;
            set
            {
                if (_showFavoritesOnly == value) return;

                _showFavoritesOnly = value;

                // プロパティ変更を通知
                OnPropertyChanged();

                // 絞り込み結果を更新
                TodosView.Refresh();

                // 表示件数を更新
                OnPropertyChanged(nameof(FilteredCount));
            }
        }

    // 期限切れ状態の一覧更新が予約されているか
        private bool _overdueRefreshPending = false;


// プロパティ変更通知
        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged(
            [CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }
    }
}