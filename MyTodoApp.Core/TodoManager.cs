using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MyTodoApp
{
    public class TodoManager
    {
        private readonly ObservableCollection<TodoItem> _todos = new();
        public ObservableCollection<TodoItem> Todos => _todos;

/// タスクの操作(追加、表示、完了、削除、編集)
        // 追加
        public void AddTodo(
            string trimmedTitle,
            TodoRepository repository,
            DateTime? dueDate = null,
            TodoPriority priority = TodoPriority.Medium,
            IEnumerable<int>? tagIds = null)
        {
            // DBにタスクを追加
            int id = repository.InsertTodo(
                trimmedTitle,
                dueDate,
                priority);

            // タグが指定されている場合は紐づける
            if (tagIds != null)
            {
                repository.SetTodoTags(id, tagIds);
            }

            // タスクのオブジェクトを作成
            TodoItem todo = new TodoItem
            {
                Id = id,
                Title = trimmedTitle,
                IsCompleted = false,
                DueDate = dueDate,
                Priority = priority
            };

            // タグ情報を取得
            foreach (Tag tag in repository.GetTagsForTodo(id))
            {
                todo.Tags.Add(tag);
            }

            // 一覧に追加
            _todos.Add(todo);
        }

        // 表示(絞り込み、並び替え)
        public List<TodoItem> GetFilteredAndSortedTodos(
            int filter = 0,
            int sortOption = 0)
        {
            // フィルターによる絞り込み
            var filteredTodos = _todos
                .Where(todo =>
                    filter == 0 ||
                    (filter == 1 &&
                        !todo.IsCompleted &&
                        (!todo.DueDate.HasValue ||
                         todo.DueDate.Value.Date >= DateTime.Today)) ||
                    (filter == 2 && todo.IsCompleted) ||
                    (filter == 3 &&
                        !todo.IsCompleted &&
                        todo.DueDate.HasValue &&
                        todo.DueDate.Value.Date < DateTime.Today))
                .ToList();

            // ソートによる並び替え
            switch (sortOption)
            {
                case 2:
                    filteredTodos = filteredTodos
                        .OrderBy(todo => todo.DueDate ?? DateTime.MaxValue)
                        .ToList();
                    break;

                case 3:
                    filteredTodos = filteredTodos
                        .OrderByDescending(todo => todo.Priority)
                        .ToList();
                    break;

                case 4:
                    filteredTodos = filteredTodos
                        .OrderBy(todo => todo.DueDate ?? DateTime.MaxValue)
                        .ThenByDescending(todo => todo.Priority)
                        .ToList();
                    break;
            }

            return filteredTodos;
        }

        // 完了(タスク番号)
        public bool CompleteTodo(int number, TodoRepository repository)
        {
            // Program.cs側にも同じ処理があるが、単体でも動かせるように(テスト用)
            TodoItem? todo = GetTodoByNumber(number);

            if (todo == null)
            {
                return false;
            }

            if (todo.IsCompleted)
            {
                return false;
            }

            if (!repository.UpdateTodoStatus(todo.Id, true))
            {
                return false;
            }

            todo.IsCompleted = true;

            return true;
        }

        // 完了(データベースID)(検索用)
        public bool CompleteTodoById(int id, TodoRepository repository)
        {
            TodoItem? todo = _todos.FirstOrDefault(
                item => item.Id == id);

            if (todo == null)
            {
                return false;
            }

            if (todo.IsCompleted)
            {
                return false;
            }

            if (!repository.UpdateTodoStatus(todo.Id, true))
            {
                return false;
            }

            todo.IsCompleted = true;

            return true;
        }

        // 完了状態を更新(データベースID)(チェックマーク用)
        public bool UpdateTodoStatusById(
            int id,
            bool isCompleted,
            TodoRepository repository)
        {
            // 対象のタスクを探す
            TodoItem? todo = _todos.FirstOrDefault(
                item => item.Id == id);

            if (todo == null)
            {
                return false;
            }

            // DBの完了状態を更新
            if (!repository.UpdateTodoStatus(
                todo.Id,
                isCompleted))
            {
                return false;
            }

            // TodoItemの状態も更新
            todo.IsCompleted = isCompleted;

            return true;
        }

        // 削除(タスク番号)
        public bool DeleteTodo(int number, TodoRepository repository)
        {
            TodoItem? todo = GetTodoByNumber(number);

            if (todo == null)
            {
                return false;
            }

            if (!repository.DeleteTodo(todo.Id))
            {
                return false;
            }

            _todos.Remove(todo);

            return true;
        }

        // 削除(データベースID)(検索用)
        public bool DeleteTodoById(int id, TodoRepository repository)
        {
            TodoItem? todo = _todos.FirstOrDefault(
                item => item.Id == id);

            if (todo == null)
            {
                return false;
            }

            if (!repository.DeleteTodo(todo.Id))
            {
                return false;
            }

            _todos.Remove(todo);

            return true;
        }

        // タスクの編集
        public bool UpdateTodoDetails(
            int id,
            string newTitle,
            DateTime? dueDate,
            TodoPriority priority,
            TodoRepository repository,
            IEnumerable<int>? tagIds = null)
        {
            // タスク本体を更新
            if (!repository.UpdateTodoDetails(
                id,
                newTitle,
                dueDate,
                priority))
            {
                return false;
            }

            // タグが指定されている場合は更新
            if (tagIds != null)
            {
                repository.SetTodoTags(id, tagIds);
            }

            // DBから一覧を再読み込み
            LoadTodosFromDatabase(repository);

            return true;
        }

        /// 表記方法まとめ(完了、期日、優先度)
        // 完了
        public string GetIsCompletedText(TodoItem todo)
        {
            string status;

            if (todo.IsCompleted)
            {
                status = "完了";
            }
            else if (todo.DueDate.HasValue &&
                    todo.DueDate.Value.Date < DateTime.Today)
            {
                status = "期限切れ";
            }
            else
            {
                status = "未完了";
            }

            return status;
        }


        // 期日
        public string GetDueDateText(TodoItem todo)
        {
            string dueDateText;

            if (!todo.DueDate.HasValue)
            {
                dueDateText = "未設定";
            }
            else
            {
                DateTime today = DateTime.Today;
                DateTime dueDate = todo.DueDate.Value.Date;

                int remainingDays = (dueDate - today).Days;

                if (todo.IsCompleted)
                {
                    dueDateText = dueDate.ToString("yyyy-MM-dd");
                }
                else if (remainingDays < 0)
                {
                    dueDateText = $"{dueDate:yyyy-MM-dd}(期限切れ)";
                }
                else if (remainingDays == 0)
                {
                    dueDateText = $"{dueDate:yyyy-MM-dd}(本日が期限)";
                }
                else if (remainingDays < 3)
                {
                    dueDateText = $"{dueDate:yyyy-MM-dd}(あと{remainingDays}日)";
                }
                else
                {
                    dueDateText = dueDate.ToString("yyyy-MM-dd");
                }
            }

            return dueDateText;
        }

        // 優先度
        public string GetPriorityText(TodoItem todo)
        {
            return todo.Priority switch
            {
                TodoPriority.Low => "★ 低",
                TodoPriority.Medium => "★★ 中",
                TodoPriority.High => "★★★ 高",
                _ => "不明"
            };
        }

/// その他まとめ
        // SQLとListの同期
        public void LoadTodosFromDatabase(
            TodoRepository repository)
        {
            List<TodoItem> loadedTodos =
                repository.GetAllTodos();

            _todos.Clear();

            foreach (TodoItem todo in loadedTodos)
            {
                _todos.Add(todo);
            }
        }

        //入力値チェック
        public TodoItem? GetTodoByNumber(int number)
        {
            if (number < 1 || number > _todos.Count)
            {
                return null;
            }

            return _todos[number - 1];
        }

        // 空リストチェック( > の結果は必ずtrue/falseになる)
        public bool CheckTodosExist()
        {
            return _todos.Count > 0;
        }
    }
}