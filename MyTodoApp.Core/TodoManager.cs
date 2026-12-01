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
            IEnumerable<int>? tagIds = null,
            int? parentId = null)
        {
            // DBにタスクを追加
            int id = repository.InsertTodo(
                trimmedTitle,
                dueDate,
                priority,
                parentId);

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
                Priority = priority,

                ParentId = parentId
            };

            // タグ情報を取得
            foreach (Tag tag in repository.GetTagsForTodo(id))
            {
                todo.Tags.Add(tag);
            }

            // 一覧に追加
            _todos.Add(todo);

            // サブタスクを追加した場合、親を展開する
            if (parentId.HasValue)
            {
                TodoItem? parent = _todos.FirstOrDefault(
                    item => item.Id == parentId.Value);

                if (parent != null)
                {
                    parent.IsExpanded = true;
                }
            }

            // 親タスクの子タスク情報を更新
            RefreshParentChildInfo();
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
        public bool CompleteTodo(
            int number,
            TodoRepository repository)
        {
            TodoItem? todo = GetTodoByNumber(number);

            if (todo == null || todo.IsCompleted)
            {
                return false;
            }

            return UpdateTodoStatusById(
                todo.Id,
                true,
                repository);
        }

        // 完了(データベースID)(検索用)
        public bool CompleteTodoById(
            int id,
            TodoRepository repository)
        {
            TodoItem? todo = _todos.FirstOrDefault(
                item => item.Id == id);

            if (todo == null || todo.IsCompleted)
            {
                return false;
            }

            return UpdateTodoStatusById(
                todo.Id,
                true,
                repository);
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

            bool updated;

            // 親タスクかサブタスクかで処理を分ける
            if (todo.ParentId.HasValue)
            {
                // サブタスクの場合
                // 自分と親の状態を更新
                updated = repository.UpdateChildAndParentStatus(
                    todo.Id,
                    isCompleted,
                    todo.ParentId.Value);
            }
            else
            {
                // 親タスクの場合
                // 親と全ての子タスクを更新
                updated = repository.UpdateTodoStatusWithChildren(
                    todo.Id,
                    isCompleted);
            }

            // データベースの更新に失敗した場合
            if (!updated)
            {
                return false;
            }

            // メモリ上の状態も更新
            todo.IsCompleted = isCompleted;

            // サブタスクの場合
            if (todo.ParentId.HasValue)
            {
                // 親タスクを取得
                TodoItem? parent = _todos.FirstOrDefault(
                    item => item.Id == todo.ParentId.Value);

                if (parent != null)
                {
                    // 親に紐づく子タスクを取得
                    var children = _todos
                        .Where(item =>
                            item.ParentId == parent.Id)
                        .ToList();

                    // 全て完了しているか確認
                    parent.IsCompleted = children.All(
                        child => child.IsCompleted);
                }
            }
            else
            {
                // 親タスクの場合は子タスクも更新
                var children = _todos
                    .Where(item => item.ParentId == todo.Id)
                    .ToList();

                foreach (TodoItem child in children)
                {
                    child.IsCompleted = isCompleted;
                }
            }

            // 親タスクの進捗情報を更新
            RefreshParentChildInfo();

            return true;
        }

        // 削除（タスク番号）
        public bool DeleteTodo(
            int number,
            TodoRepository repository)
        {
            TodoItem? todo = GetTodoByNumber(number);

            if (todo == null)
            {
                return false;
            }

            return DeleteTodoById(todo.Id, repository);
        }

        // 削除(データベースID)(検索用)
        public bool DeleteTodoById(
            int id,
            TodoRepository repository)
        {
            // 削除対象のタスクを探す
            TodoItem? todo = _todos.FirstOrDefault(
                item => item.Id == id);

            if (todo == null)
            {
                return false;
            }

            // 子タスクを取得
            var children = _todos
                .Where(item => item.ParentId == todo.Id)
                .ToList();

            // データベースから削除
                // 親タスクの場合はSQLite側で子も削除される
            if (!repository.DeleteTodo(todo.Id))
            {
                return false;
            }

            // メモリ上の子タスクを削除
            foreach (TodoItem child in children)
            {
                _todos.Remove(child);
            }

            // 親タスクを削除
            _todos.Remove(todo);

            // 親タスクの子タスク情報を更新
            RefreshParentChildInfo();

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

            // 親子関係の情報を更新
            RefreshParentChildInfo();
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

        // 親タスクの子タスク情報を更新
        private void RefreshParentChildInfo()
        {
            // すべてのタスクの最後判定をリセット
            foreach (TodoItem todo in _todos)
            {
                todo.IsLastSubtask = false;
            }

            // すべての親タスクを確認
            foreach (TodoItem parent in _todos.Where(
                item => item.ParentId == null))
            {
                // 親に紐づいているサブタスクを取得
                // 表示順に合わせてID順に並べる
                List<TodoItem> children = _todos
                    .Where(child => child.ParentId == parent.Id)
                    .OrderBy(child => child.Id)
                    .ToList();

                // 子タスクを持っているか更新
                parent.HasChildren = children.Count > 0;

                // 最後のサブタスクを判定
                for (int i = 0; i < children.Count; i++)
                {
                    children[i].IsLastSubtask =
                        i == children.Count - 1;
                }
            }
        }
    }
}