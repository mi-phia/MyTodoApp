using System;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;

namespace MyTodoApp
{
    public class TodoItem : INotifyPropertyChanged
    {
// プロパティの値を保存する変数
        private int _id;
        private string _title = "";
        private bool _isCompleted;
        private DateTime? _dueDate;
        private TimeOnly? _dueTime;
        private TodoPriority _priority = TodoPriority.Medium;

        // タスクの表示順
        private int _sortOrder;


    // サブタスク関連
        // 親タスクのID（通常ならnull）
        private int? _parentId;

        // 子タスクを持っているか
        private bool _hasChildren;

        // 子タスクを展開しているか
        private bool _isExpanded = true;

        // サブタスクかどうか
        public bool IsSubtask => ParentId.HasValue;

    // 識別関連
        // タスクに付いているタグ
        public ObservableCollection<Tag> Tags { get; } = new();

        // 所属しているリストのID（通常ならnull）
        private int? _listId;

        // お気に入り状態
        private bool _isFavorite;

        // アーカイブ状態
        private bool _isArchived;


// 以下、変数のプロパティ
        // ID
        public int Id
        {
            get => _id;
            set
            {
                if (_id == value) return;
                _id = value;
                OnPropertyChanged();
            }
        }

        // タスク名
        public string Title
        {
            get => _title;
            set
            {
                if (_title == value) return;
                _title = value;
                OnPropertyChanged();
            }
        }

        // 完了状態
        public bool IsCompleted
        {
            get => _isCompleted;
            set
            {
                if (_isCompleted == value) return;

                _isCompleted = value;
                OnPropertyChanged();

                // 期限切れ状態も更新する
                OnPropertyChanged(nameof(IsOverdue));
            }
        }

        // 期限
        public DateTime? DueDate
        {
            get => _dueDate;
            set
            {
                if (_dueDate == value) return;

                _dueDate = value;
                OnPropertyChanged();

                // 期限切れ状態も更新する
                OnPropertyChanged(nameof(IsOverdue));
            }
        }

        // 期限の時刻
        public TimeOnly? DueTime
        {
            get => _dueTime;
            set
            {
                if (_dueTime == value) return;

                _dueTime = value;
                OnPropertyChanged();

                // 期限切れ状態も更新する
                OnPropertyChanged(nameof(IsOverdue));
            }
        }

        // 優先度
        public TodoPriority Priority
        {
            get => _priority;
            set
            {
                if (_priority == value) return;
                _priority = value;
                OnPropertyChanged();
            }
        }

        // タスクの表示順
        public int SortOrder
        {
            get => _sortOrder;
            set
            {
                if (_sortOrder == value) return;

                _sortOrder = value;
                OnPropertyChanged();
            }
        }


        // サブタスク関連
        // 親タスクのID
        public int? ParentId
        {
            get => _parentId;
            set
            {
                if (_parentId == value) return;

                _parentId = value;
                OnPropertyChanged();

                // サブタスクかどうかの変更も通知
                OnPropertyChanged(nameof(IsSubtask));
            }
        }

        // 子タスクをもっているかどうか
        public bool HasChildren
        {
            get => _hasChildren;
            set
            {
                if (_hasChildren == value) return;

                _hasChildren = value;
                OnPropertyChanged();
            }
        }

        // 子タスクの展開状態
        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (_isExpanded == value) return;

                _isExpanded = value;
                OnPropertyChanged();
            }
        }

    // 識別関連
        // 所属しているリストのID
        public int? ListId
        {
            get => _listId;
            set
            {
                if (_listId == value) return;

                _listId = value;
                OnPropertyChanged();
            }
        }

        // お気に入り状態
        public bool IsFavorite
        {
            get => _isFavorite;
            set
            {
                if (_isFavorite == value) return;

                _isFavorite = value;
                OnPropertyChanged();
            }
        }

        // アーカイブ状態
        public bool IsArchived
        {
            get => _isArchived;
            set
            {
                if (_isArchived == value) return;

                _isArchived = value;
                OnPropertyChanged();
            }
        }

// 期限切れ関係
        // 期限切れかどうか
        public bool IsOverdue =>
            !IsCompleted &&
            DueDate.HasValue &&
            (
                // 時刻が設定されている場合
                DueTime.HasValue

                    // 日付と時刻を合わせて現在時刻と比較
                    ? DueDate.Value.Date.Add(
                        DueTime.Value.ToTimeSpan()) < DateTime.Now

                    // 時刻が未設定の場合は従来どおり日付だけで比較
                    : DueDate.Value.Date < DateTime.Today
            );

        // 期限切れ状態を再通知する
        public void NotifyOverdueStatusChanged()
        {
            OnPropertyChanged(nameof(IsOverdue));
        }


        // プロパティ変更通知イベント
        public event PropertyChangedEventHandler? PropertyChanged;

        // プロパティ変更通知
        private void OnPropertyChanged(
            [CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }

    // TodoItemの区切り
    }

    // 優先度の列挙
    public enum TodoPriority
    {
        Low = 1,
        Medium = 2,
        High = 3
    }
}