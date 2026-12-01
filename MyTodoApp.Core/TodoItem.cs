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
        private TodoPriority _priority = TodoPriority.Medium;

        // 親タスクのID（通常のタスクならnull）
        private int? _parentId;

        // タスクに付いているタグ
        public ObservableCollection<Tag> Tags { get; } = new();

        // プロパティ変更通知イベント
        public event PropertyChangedEventHandler? PropertyChanged;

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

        // プロパティ変更通知
        private void OnPropertyChanged(
            [CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }

        // 期限切れかどうか
        public bool IsOverdue =>
            !IsCompleted &&
            DueDate.HasValue &&
            DueDate.Value.Date < DateTime.Today;

        // サブタスクかどうか
        public bool IsSubtask => ParentId.HasValue;

        // 子タスクを持っているか
        private bool _hasChildren;

        // 子タスクを展開しているか
        private bool _isExpanded = true;

        // サブタスクの総数
        private int _subtaskCount;

        // 完了したサブタスクの数
        private int _completedSubtaskCount;

        // 最後のサブタスクかどうか
        private bool _isLastSubtask;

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

        // サブタスクの総数
        public int SubtaskCount
        {
            get => _subtaskCount;
            set
            {
                if (_subtaskCount == value) return;

                _subtaskCount = value;
                OnPropertyChanged();

                // 進捗率と表示文字列の更新を通知
                OnPropertyChanged(nameof(SubtaskProgress));
                OnPropertyChanged(nameof(SubtaskProgressText));
            }
        }

        // 完了したサブタスクの数
        public int CompletedSubtaskCount
        {
            get => _completedSubtaskCount;
            set
            {
                if (_completedSubtaskCount == value) return;

                _completedSubtaskCount = value;
                OnPropertyChanged();

                // 進捗率と表示文字列の更新を通知
                OnPropertyChanged(nameof(SubtaskProgress));
                OnPropertyChanged(nameof(SubtaskProgressText));
            }
        }

        // 最後のサブタスクかどうか
        public bool IsLastSubtask
        {
            get => _isLastSubtask;
            set
            {
                if (_isLastSubtask == value) return;

                _isLastSubtask = value;
                OnPropertyChanged();
            }
        }

        // 進捗率（0～100）
        public double SubtaskProgress =>
            SubtaskCount == 0
                ? 0
                : (double)CompletedSubtaskCount / SubtaskCount * 100;

        // 進捗状況の表示文字列
        public string SubtaskProgressText =>
            $"{CompletedSubtaskCount} / {SubtaskCount} 件完了";
    }

    // 優先度
    public enum TodoPriority
    {
        Low = 1,
        Medium = 2,
        High = 3
    }
}