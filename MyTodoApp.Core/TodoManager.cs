using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MyTodoApp
{
    public class TodoManager
    {
        // タスク一覧
        private readonly ObservableCollection<TodoItem> _todos = new();
        public ObservableCollection<TodoItem> Todos => _todos;

        // リスト一覧
        private readonly ObservableCollection<TodoList> _todoLists = new();
        public ObservableCollection<TodoList> TodoLists => _todoLists;


/// タスクの操作(追加、表示、完了、削除、編集)
        // 追加
        public void AddTodo(
            string trimmedTitle,
            TodoRepository repository,
            DateTime? dueDate = null,
            TodoPriority priority = TodoPriority.Medium,
            IEnumerable<int>? tagIds = null,
            int? parentId = null,
            int? listId = null,
            TimeOnly? dueTime = null)
        {
            // 登録するリストID
            int? assignedListId = listId;


            // サブタスクの場合は親タスクのリストを引き継ぐ
            TodoItem? parentTodo = null;

            if (parentId.HasValue)
            {
                parentTodo = _todos.FirstOrDefault(
                    item => item.Id == parentId.Value);

                if (parentTodo == null)
                {
                    throw new InvalidOperationException(
                        "親タスクが見つかりません。");
                }

                // サブタスクを親タスクにすることはできない
                if (parentTodo.IsSubtask)
                {
                    throw new InvalidOperationException(
                        "サブタスクを親タスクに指定することはできません。");
                }
                
                assignedListId = parentTodo.ListId;
            }

            // DBにタスク・親タスク・タグを一括登録
            int id = repository.InsertTodoWithRelations(
                trimmedTitle,
                dueDate,
                priority,
                parentId,
                assignedListId,
                dueTime,
                tagIds);

            // サブタスクを追加した場合、メモリ上の親タスクを未完了にする
            if (parentTodo != null)
            {
                parentTodo.IsCompleted = false;
            }

            // タスクのオブジェクトを作成
            TodoItem todo = new TodoItem
            {
                Id = id,
                Title = trimmedTitle,
                IsCompleted = false,
                DueDate = dueDate,
                DueTime = dueTime,
                Priority = priority,
                ParentId = parentId,
                ListId = assignedListId,

                // 同じ親・同じリストに所属するタスクの最後に追加
                SortOrder = _todos
                    .Where(item =>
                        item.ListId == assignedListId &&
                        item.ParentId == parentId)
                    .Select(item => item.SortOrder)
                    .DefaultIfEmpty(-1)
                    .Max() + 1                  
            };

            // タグ情報を取得
            foreach (Tag tag in repository.GetTagsForTodo(id))
            {
                todo.Tags.Add(tag);
            }

            // 一覧に追加
            _todos.Add(todo);

            // サブタスクを追加した場合、親を展開する
            if (parentTodo != null)
            {
                parentTodo.IsExpanded = true;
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
                        !todo.IsOverdue) ||
                    (filter == 2 && todo.IsCompleted) ||
                    (filter == 3 && todo.IsOverdue))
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

        // リスト内のすべてのタスクを削除（サブタスクも含む）
        public bool DeleteAllTodosInList(
            int listId,
            TodoRepository repository)
        {
            // 対象リストに所属するタスクを取得
            var deletedIds = new HashSet<int>(
                _todos
                    .Where(todo => todo.ListId == listId)
                    .Select(todo => todo.Id));

            // 対象タスクが存在しない場合
            if (deletedIds.Count == 0)
            {
                return false;
            }

            // 親タスクに紐づくサブタスクも削除対象にする
            bool added;

            do
            {
                added = false;

                foreach (TodoItem todo in _todos)
                {
                    if (todo.ParentId.HasValue &&
                        deletedIds.Contains(todo.ParentId.Value) &&
                        deletedIds.Add(todo.Id))
                    {
                        added = true;
                    }
                }

            } while (added);

            // データベースからリスト内のタスクを一括削除
            if (!repository.DeleteTodosByListId(listId))
            {
                return false;
            }

            // アプリ内のタスク一覧から削除
            foreach (TodoItem todo in _todos
                .Where(todo => deletedIds.Contains(todo.Id))
                .ToList())
            {
                _todos.Remove(todo);
            }

            // 親子関係の情報を更新
            RefreshParentChildInfo();

            return true;
        }

        // 編集
        public bool UpdateTodoDetails(
            int id,
            string newTitle,
            DateTime? dueDate,
            TodoPriority priority,
            TodoRepository repository,
            IEnumerable<int>? tagIds = null,
            TimeOnly? dueTime = null)
        {
            // タスク本体とタグを一括更新
            if (!repository.UpdateTodoDetails(
                id,
                newTitle,
                dueDate,
                priority,
                dueTime: dueTime,
                tagIds: tagIds))
            {
                return false;
            }

            // サブタスクの展開状態を保存
            var expansionStates = _todos.ToDictionary(
                todo => todo.Id,
                todo => todo.IsExpanded);

            // DBから一覧を再読み込み
            LoadTodosFromDatabase(repository);

            // 保存していた展開状態を復元
            foreach (TodoItem todo in _todos)
            {
                if (expansionStates.TryGetValue(
                    todo.Id,
                    out bool isExpanded))
                {
                    todo.IsExpanded = isExpanded;
                }
            }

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
            else if (todo.IsOverdue)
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
                else if (todo.IsOverdue)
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


// リスト関連
        // リストを追加
        public TodoList AddTodoList(
            string name,
            TodoRepository repository,
            string emoji = "")
        {
            // データベースにリストを追加
            int id = repository.InsertTodoList(name, emoji);

            // リストのオブジェクトを作成
            TodoList todoList = new TodoList
            {
                Id = id,
                Name = name.Trim(),
                Emoji = emoji
            };

            // アプリ内の一覧にも追加
            _todoLists.Add(todoList);

            return todoList;
        }

        // リスト名を変更
        public bool UpdateTodoListName(
            int id,
            string name,
            TodoRepository repository,
            string? emoji = null)
        {
            // 対象のリストを取得
            TodoList? todoList = _todoLists.FirstOrDefault(
                item => item.Id == id);

            // リストが存在しない場合
            if (todoList == null)
            {
                return false;
            }

            // データベースの名前を変更
            bool updated = repository.UpdateTodoListName(
                id,
                name,
                emoji);

            if (!updated)
            {
                return false;
            }

            // アプリ内の名前も変更
            todoList.Name = name.Trim();

            // 絵文字が指定されている場合は更新
            if (emoji != null)
            {
                todoList.Emoji = emoji;
            }

            return true;
        }

        // リストを削除
        public bool DeleteTodoList(
            int id,
            TodoRepository repository)
        {
            // 対象のリストを取得
            TodoList? todoList = _todoLists.FirstOrDefault(
                item => item.Id == id);

            if (todoList == null)
            {
                return false;
            }

            // データベースからリストを削除
            bool deleted = repository.DeleteTodoList(id);

            if (!deleted)
            {
                return false;
            }

            // 削除対象リストに所属するタスクを取得
            var deletedIds = new HashSet<int>(
                _todos
                    .Where(todo => todo.ListId == id)
                    .Select(todo => todo.Id));

            // 親タスクに紐づくサブタスクも削除対象にする
            bool added;

            do
            {
                added = false;

                foreach (TodoItem todo in _todos)
                {
                    if (todo.ParentId.HasValue &&
                        deletedIds.Contains(todo.ParentId.Value) &&
                        deletedIds.Add(todo.Id))
                    {
                        added = true;
                    }
                }

            } while (added);

            // アプリ内のタスク一覧から削除
            foreach (TodoItem todo in _todos
                .Where(todo => deletedIds.Contains(todo.Id))
                .ToList())
            {
                _todos.Remove(todo);
            }

            // リスト一覧から削除
            _todoLists.Remove(todoList);

            // 親子関係の情報を更新
            RefreshParentChildInfo();

            return true;
        }

        // タスクを別のリストへ移動
        public bool MoveTodoToList(
            int id,
            int? listId,
            TodoRepository repository)
        {
            // 移動対象のタスクを取得
            TodoItem? todo = _todos.FirstOrDefault(
                item => item.Id == id);

            // タスクが存在しない場合
            if (todo == null)
            {
                return false;
            }

            // サブタスク単独では移動できない
            if (todo.ParentId.HasValue)
            {
                return false;
            }

            // 移動先のリストが存在するか確認
            if (listId.HasValue &&
                !_todoLists.Any(item => item.Id == listId.Value))
            {
                return false;
            }

            // すでに同じリストに所属している場合
            if (todo.ListId == listId)
            {
                return true;
            }

            // 移動先の末尾となる並び順を取得
            int nextSortOrder = _todos
                .Where(item =>
                    item.Id != id &&
                    item.ListId == listId &&
                    !item.ParentId.HasValue)
                .Select(item => item.SortOrder)
                .DefaultIfEmpty(-1)
                .Max() + 1;

            // データベースの所属先と並び順を変更
            bool updated = repository.UpdateTodoListIdWithChildren(
                id,
                listId,
                nextSortOrder);

            if (!updated)
            {
                return false;
            }

            // メモリ上の親タスクも更新
            todo.ListId = listId;

            todo.SortOrder = nextSortOrder;

            // メモリ上のサブタスクも更新
            foreach (TodoItem child in _todos.Where(
                item => item.ParentId == id))
            {
                child.ListId = listId;
            }

            return true;
        }

        // データベースからリスト一覧を読み込む
        public void LoadTodoListsFromDatabase(
            TodoRepository repository)
        {
            // データベースからリストを取得
            List<TodoList> loadedLists =
                repository.GetAllTodoLists();

            // 現在の一覧をクリア
            _todoLists.Clear();

            // 新しい一覧を追加
            foreach (TodoList todoList in loadedLists)
            {
                _todoLists.Add(todoList);
            }
        }


// 更新関連
        // 親タスクが子タスクを持っているか更新
        private void RefreshParentChildInfo()
        {
            foreach (TodoItem parent in _todos.Where(
                item => item.ParentId == null))
            {
                // この親に紐づいている子タスクが存在するか
                parent.HasChildren = _todos.Any(
                    child => child.ParentId == parent.Id);
            }
        }

        // お気に入り状態を更新
        public bool UpdateTodoFavoriteById(
            int id,
            bool isFavorite,
            TodoRepository repository)
        {
            // 対象のタスクを探す
            TodoItem? todo = _todos.FirstOrDefault(
                item => item.Id == id);

            // タスクが見つからない場合
            if (todo == null)
            {
                return false;
            }

            // データベースのお気に入り状態を更新
            bool updated = repository.UpdateTodoFavorite(
                id,
                isFavorite);

            // データベースの更新に失敗した場合
            if (!updated)
            {
                return false;
            }

            // メモリ上の状態も更新
            todo.IsFavorite = isFavorite;

            return true;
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
    }
}