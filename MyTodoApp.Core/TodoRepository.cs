using Microsoft.Data.Sqlite;
using System.Globalization;

namespace MyTodoApp
{
    public class TodoRepository
    {
/// 以下、基本設定
    // データベースの保存位置の入れ場所
        private readonly string _databasePath;

    //　builder(設定)の入れ場所
        private readonly string _connectionString = "";

    // 接続準備
        private SqliteConnection CreateConnection()
        {
            return new SqliteConnection(_connectionString);
        }

    // コンストラクター(保存先の設定、フォルダ作成)
        public TodoRepository(string? databasePath = null)
        {
            // デフォルトの保存先
            string defaultPath =            
                Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "MyTodoApp",
                    "todos.db");

            // 引数があれば、それが保存先になる(単体テストで使用)
            _databasePath = Path.GetFullPath(
                databasePath ?? defaultPath);
          
            //保存先のフォルダー作成
            Directory.CreateDirectory(
               Path.GetDirectoryName(_databasePath)!);

            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                ForeignKeys = true
            };

            _connectionString = builder.ToString();
        }


/// 以下、初期化まとめ
    // 初期化設定
        public void InitializeDatabase()
        {
            // 接続準備→開始
            using var connection = CreateConnection();
            connection.Open();

            // トランザクション(一括処理)の準備
            using var transaction = connection.BeginTransaction();

            try
            {
                // テーブルの作成
                CreateTodoTable(connection, transaction);

                // タグ用テーブルの作成
                CreateTagTables(connection, transaction);

                // リスト用テーブルの作成
                CreateTodoListsTable(connection, transaction);

                // 親タスクIDの列を確認・追加
                EnsureTodoParentIdColumn(connection, transaction);

                // タグの色列を確認・追加
                EnsureTagColorColumn(connection, transaction);

                // リストIDの列を確認・追加
                EnsureTodoListIdColumn(connection, transaction);

                // お気に入り列を確認・追加
                EnsureTodoFavoriteColumn(connection, transaction);

                // 時刻列を確認・追加
                EnsureTodoDueTimeColumn(connection, transaction);


                // タグの並び順列を確認・追加
                EnsureTagSortOrderColumn(connection, transaction);

                // リストの並び順列を確認・追加
                EnsureTodoListSortOrderColumn(connection, transaction);

                // タスクの並び順列を確認・追加
                EnsureTodoSortOrderColumn(connection, transaction);

                // インデックスの作成
                CreateTodoIndex(connection, transaction);

                transaction.Commit();
            }
            catch 
            {
                // キャンセルされたら全て巻き戻る
                transaction.Rollback();
                throw;
            }
        }

    // テーブル作成
        private void CreateTodoTable(SqliteConnection connection,SqliteTransaction transaction)
        {
            using var command = connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText = @"
                CREATE TABLE IF NOT EXISTS Todos
                (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Title TEXT NOT NULL,
                    IsCompleted INTEGER NOT NULL DEFAULT 0,
                    DueDate TEXT NULL,
                    DueTime TEXT NULL,
                    Priority INTEGER NOT NULL DEFAULT 2,
                    SortOrder INTEGER NOT NULL DEFAULT 0,

                    -- 親タスクのID
                    ParentId INTEGER NULL,

                    -- 親タスクが削除されたら子タスクも削除
                    FOREIGN KEY (ParentId)
                        REFERENCES Todos(Id)
                        ON DELETE CASCADE
                );
            ";

            command.ExecuteNonQuery();
        }

    // インデックス作成
        private void CreateTodoIndex(SqliteConnection connection, SqliteTransaction transaction)
        {
            using var command = connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText = @"
                CREATE UNIQUE INDEX IF NOT EXISTS
                    IX_Todos_Title_NoCase
                ON Todos (Title COLLATE NOCASE);

                CREATE INDEX IF NOT EXISTS
                    IX_Todos_ListId
                ON Todos (ListId);
            ";

            command.ExecuteNonQuery();
        }


    // タグ用テーブルの作成
        private void CreateTagTables(
            SqliteConnection connection,
            SqliteTransaction transaction)
        {
            using var command = connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText = @"
                CREATE TABLE IF NOT EXISTS Tags
                (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    Color TEXT NOT NULL DEFAULT '#87CEFA',
                    SortOrder INTEGER NOT NULL DEFAULT 0
                );

                CREATE TABLE IF NOT EXISTS TodoTags
                (
                    TodoId INTEGER NOT NULL,
                    TagId INTEGER NOT NULL,

                    PRIMARY KEY (TodoId, TagId),

                    FOREIGN KEY (TodoId)
                        REFERENCES Todos(Id)
                        ON DELETE CASCADE,

                    FOREIGN KEY (TagId)
                        REFERENCES Tags(Id)
                        ON DELETE CASCADE
                );

                CREATE INDEX IF NOT EXISTS
                    IX_TodoTags_TagId
                ON TodoTags(TagId);
            ";

            command.ExecuteNonQuery();
        }

        // TagsテーブルにColor列があるか確認
        private void EnsureTagColorColumn(
            SqliteConnection connection,
            SqliteTransaction transaction)
        {
            bool hasColorColumn = false;

            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText = "PRAGMA table_info(Tags);";

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    // 2番目の列がカラム名
                    string columnName = reader.GetString(1);

                    if (columnName == "Color")
                    {
                        hasColorColumn = true;
                        break;
                    }
                }
            }

            // Color列がなければ追加
            if (!hasColorColumn)
            {
                using var command = connection.CreateCommand();

                command.Transaction = transaction;

                command.CommandText = @"
                    ALTER TABLE Tags
                    ADD COLUMN Color TEXT NOT NULL
                    DEFAULT '#87CEFA';
                ";

                command.ExecuteNonQuery();
            }
        }

        // TagsテーブルにSortOrder列があるか確認
        private void EnsureTagSortOrderColumn(
            SqliteConnection connection,
            SqliteTransaction transaction)
        {
            bool hasSortOrderColumn = false;

            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText = "PRAGMA table_info(Tags);";

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    // 2番目の列がカラム名
                    string columnName = reader.GetString(1);

                    if (columnName == "SortOrder")
                    {
                        hasSortOrderColumn = true;
                        break;
                    }
                }
            }

            // SortOrder列がなければ追加
            if (!hasSortOrderColumn)
            {
                using var command = connection.CreateCommand();

                command.Transaction = transaction;

                command.CommandText = @"
                    ALTER TABLE Tags
                    ADD COLUMN SortOrder INTEGER NOT NULL
                    DEFAULT 0;
                ";

                command.ExecuteNonQuery();
            }
        }

        // TodosテーブルにParentId列があるか確認・追加
        private void EnsureTodoParentIdColumn(
            SqliteConnection connection,
            SqliteTransaction transaction)
        {
            bool hasParentIdColumn = false;

            // 現在のテーブル構造を確認
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText = "PRAGMA table_info(Todos);";

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    // 2番目の列からカラム名を取得
                    string columnName = reader.GetString(1);

                    if (columnName == "ParentId")
                    {
                        hasParentIdColumn = true;
                        break;
                    }
                }
            }

            // ParentId列がなければ追加
            if (!hasParentIdColumn)
            {
                using var command = connection.CreateCommand();

                command.Transaction = transaction;

                command.CommandText = @"
            ALTER TABLE Todos
            ADD COLUMN ParentId INTEGER NULL
            REFERENCES Todos(Id)
            ON DELETE CASCADE;
        ";

                command.ExecuteNonQuery();
            }
        }

        // リスト用テーブルの作成
        private void CreateTodoListsTable(
            SqliteConnection connection,
            SqliteTransaction transaction)
        {
            using var command = connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText = @"
                CREATE TABLE IF NOT EXISTS TodoLists
                (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    Emoji TEXT NOT NULL DEFAULT '',
                    SortOrder INTEGER NOT NULL DEFAULT 0
                );
            ";

            command.ExecuteNonQuery();
        }

        // TodosテーブルにListId列があるか確認・追加
        private void EnsureTodoListIdColumn(
            SqliteConnection connection,
            SqliteTransaction transaction)
        {
            bool hasListIdColumn = false;

            // 現在のテーブル構造を確認
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText = "PRAGMA table_info(Todos);";

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    // 2番目の列からカラム名を取得
                    string columnName = reader.GetString(1);

                    if (columnName == "ListId")
                    {
                        hasListIdColumn = true;
                        break;
                    }
                }
            }

            // ListId列がなければ追加
            if (!hasListIdColumn)
            {
                using var command = connection.CreateCommand();

                command.Transaction = transaction;

                command.CommandText = @"
                    ALTER TABLE Todos
                    ADD COLUMN ListId INTEGER NULL
                    REFERENCES TodoLists(Id)
                    ON DELETE CASCADE;
                ";

                command.ExecuteNonQuery();
            }
        }

        // TodosテーブルにIsFavorite列があるか確認・追加
        private void EnsureTodoFavoriteColumn(
            SqliteConnection connection,
            SqliteTransaction transaction)
        {
            bool hasFavoriteColumn = false;

            // 現在のテーブル構造を確認
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText = "PRAGMA table_info(Todos);";

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    // 2番目の列からカラム名を取得
                    string columnName = reader.GetString(1);

                    if (columnName == "IsFavorite")
                    {
                        hasFavoriteColumn = true;
                        break;
                    }
                }
            }

            // IsFavorite列がなければ追加
            if (!hasFavoriteColumn)
            {
                using var command = connection.CreateCommand();

                command.Transaction = transaction;

                command.CommandText = @"
                    ALTER TABLE Todos
                    ADD COLUMN IsFavorite INTEGER NOT NULL
                    DEFAULT 0;
        ";

                command.ExecuteNonQuery();
            }
        }

        // TodosテーブルにDueTime列があるか確認・追加
        private void EnsureTodoDueTimeColumn(
            SqliteConnection connection,
            SqliteTransaction transaction)
        {
            bool hasDueTimeColumn = false;

            // 現在のテーブル構造を確認
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText = "PRAGMA table_info(Todos);";

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    // 2番目の列からカラム名を取得
                    string columnName = reader.GetString(1);

                    if (columnName == "DueTime")
                    {
                        hasDueTimeColumn = true;
                        break;
                    }
                }
            }

            // DueTime列がなければ追加
            if (!hasDueTimeColumn)
            {
                using var command = connection.CreateCommand();

                command.Transaction = transaction;

                command.CommandText = @"
                    ALTER TABLE Todos
                    ADD COLUMN DueTime TEXT NULL;
                ";

                command.ExecuteNonQuery();
            }
        }

        // TodoListsテーブルにSortOrder列があるか確認
        private void EnsureTodoListSortOrderColumn(
            SqliteConnection connection,
            SqliteTransaction transaction)
        {
            bool hasSortOrderColumn = false;

            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText = "PRAGMA table_info(TodoLists);";

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    string columnName = reader.GetString(1);

                    if (columnName == "SortOrder")
                    {
                        hasSortOrderColumn = true;
                        break;
                    }
                }
            }

            // SortOrder列がなければ追加
            if (!hasSortOrderColumn)
            {
                using var command = connection.CreateCommand();

                command.Transaction = transaction;

                command.CommandText = @"
                    ALTER TABLE TodoLists
                    ADD COLUMN SortOrder INTEGER NOT NULL
                    DEFAULT 0;
                ";

                command.ExecuteNonQuery();
            }
        }

        // TodosテーブルにSortOrder列があるか確認
        private void EnsureTodoSortOrderColumn(
            SqliteConnection connection,
            SqliteTransaction transaction)
        {
            bool hasSortOrderColumn = false;

            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText = "PRAGMA table_info(Todos);";

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    string columnName = reader.GetString(1);

                    if (columnName == "SortOrder")
                    {
                        hasSortOrderColumn = true;
                        break;
                    }
                }
            }

            // SortOrder列がなければ追加
            if (!hasSortOrderColumn)
            {
                using var command = connection.CreateCommand();

                command.Transaction = transaction;

                command.CommandText = @"
            ALTER TABLE Todos
            ADD COLUMN SortOrder INTEGER NOT NULL
            DEFAULT 0;

            UPDATE Todos
            SET SortOrder = Id;
        ";

                command.ExecuteNonQuery();
            }
        }


/// 操作メソッドまとめ(追加、獲得、完了、削除、編集、検索)
    // 追加
        public int InsertTodo(
            string title,
            DateTime? dueDate = null,
            TodoPriority priority = TodoPriority.Medium,
            int? parentId = null,
            int? listId = null,
            TimeOnly? dueTime = null)
        {
            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                INSERT INTO Todos
                    (
                        Title,
                        IsCompleted,
                        DueDate,
                        DueTime,
                        Priority,
                        ParentId,
                        ListId,
                        SortOrder
                    )
                VALUES
                    (
                        $title,
                        $isCompleted,
                        $dueDate,
                        $dueTime,
                        $priority,
                        $parentId,
                        $listId,
                        COALESCE(
                            (
                                SELECT MAX(SortOrder) + 1
                                FROM Todos
                                WHERE ListId IS $listId
                                AND ParentId IS $parentId
                            ),
                            0
                        )
                    );

                SELECT last_insert_rowid();
            ";

            command.Parameters.AddWithValue("$title", title);
            command.Parameters.AddWithValue("$isCompleted", false);

            if (dueDate.HasValue)
            {
                command.Parameters.AddWithValue(
                    "$dueDate",
                    dueDate.Value.ToString("yyyy-MM-dd"));
            }
            else
            {
                command.Parameters.AddWithValue("$dueDate", DBNull.Value);
            }

            // 時刻を登録
            if (dueTime.HasValue)
            {
                command.Parameters.AddWithValue(
                    "$dueTime",
                    dueTime.Value.ToString(
                        "HH:mm",
                        CultureInfo.InvariantCulture));
            }
            else
            {
                command.Parameters.AddWithValue(
                    "$dueTime",
                    DBNull.Value);
            }

            command.Parameters.AddWithValue("$priority", (int)priority);

            // 親タスクIDを登録
            if (parentId.HasValue)
            {
                command.Parameters.AddWithValue(
                    "$parentId",
                    parentId.Value);
            }
            else
            {
                command.Parameters.AddWithValue(
                    "$parentId",
                    DBNull.Value);
            }

            // 所属リストIDを登録
            if (listId.HasValue)
            {
                command.Parameters.AddWithValue(
                    "$listId",
                    listId.Value);
            }
            else
            {
                command.Parameters.AddWithValue(
                    "$listId",
                    DBNull.Value);
            }

            long id = (long)command.ExecuteScalar()!;

            return checked((int)id);
        }

        // より安全な追加
        public int InsertTodoWithRelations(
            string title,
            DateTime? dueDate = null,
            TodoPriority priority = TodoPriority.Medium,
            int? parentId = null,
            int? listId = null,
            TimeOnly? dueTime = null,
            IEnumerable<int>? tagIds = null)
        {
            // 重複するタグIDを除去
            List<int> uniqueTagIds =
                tagIds?.Distinct().ToList() ?? new();

            using var connection = CreateConnection();
            connection.Open();

            // 一連の更新を開始
            using var transaction = connection.BeginTransaction();

            try
            {
                int id;

                // ① タスクを登録
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;

                    command.CommandText = @"
                    INSERT INTO Todos
                    (
                        Title,
                        IsCompleted,
                        DueDate,
                        DueTime,
                        Priority,
                        ParentId,
                        ListId,
                        SortOrder
                    )
                    VALUES
                    (
                        $title,
                        $isCompleted,
                        $dueDate,
                        $dueTime,
                        $priority,
                        $parentId,
                        $listId,
                        COALESCE(
                            (
                                SELECT MAX(SortOrder) + 1
                                FROM Todos
                                WHERE ListId IS $listId
                                AND ParentId IS $parentId
                            ),
                            0
                        )
                    );

                    SELECT last_insert_rowid();
                ";

                    command.Parameters.AddWithValue(
                        "$title", title);

                    command.Parameters.AddWithValue(
                        "$isCompleted", false);

                    command.Parameters.AddWithValue(
                        "$dueDate",
                        dueDate.HasValue
                            ? dueDate.Value.ToString("yyyy-MM-dd")
                            : DBNull.Value);

                    command.Parameters.AddWithValue(
                        "$dueTime",
                        dueTime.HasValue
                            ? dueTime.Value.ToString(
                                "HH:mm",
                                CultureInfo.InvariantCulture)
                            : DBNull.Value);

                    command.Parameters.AddWithValue(
                        "$priority", (int)priority);

                    command.Parameters.AddWithValue(
                        "$parentId",
                        parentId.HasValue
                            ? parentId.Value
                            : DBNull.Value);

                    command.Parameters.AddWithValue(
                        "$listId",
                        listId.HasValue
                            ? listId.Value
                            : DBNull.Value);

                    long insertedId =
                        (long)command.ExecuteScalar()!;

                    id = checked((int)insertedId);
                }

                // ② サブタスクの場合は親の完了状態を更新
                if (parentId.HasValue)
                {
                    using var command = connection.CreateCommand();

                    command.Transaction = transaction;

                    command.CommandText = @"
                    UPDATE Todos
                    SET IsCompleted =
                        CASE
                            WHEN EXISTS
                            (
                                SELECT 1
                                FROM Todos
                                WHERE ParentId = $parentId
                                AND IsCompleted = 0
                            )
                            THEN 0
                            ELSE 1
                        END
                    WHERE Id = $parentId;
                ";

                    command.Parameters.AddWithValue(
                        "$parentId", parentId.Value);

                    if (command.ExecuteNonQuery() != 1)
                    {
                        throw new InvalidOperationException(
                            "親タスクの状態を更新できませんでした。");
                    }
                }

                // ③ タグを紐づける
                foreach (int tagId in uniqueTagIds)
                {
                    using var command = connection.CreateCommand();

                    command.Transaction = transaction;

                    command.CommandText = @"
                    INSERT INTO TodoTags (TodoId, TagId)
                    VALUES ($todoId, $tagId);
                ";

                    command.Parameters.AddWithValue(
                        "$todoId", id);

                    command.Parameters.AddWithValue(
                        "$tagId", tagId);

                    command.ExecuteNonQuery();
                }

                // ④ 全て成功したら一括保存
                transaction.Commit();

                return id;
            }
            catch
            {
                // 途中で失敗したら全て取り消す
                transaction.Rollback();

                throw;
            }
        }

        // リストの獲得(同期の準備)
        // タスクとタグを一括取得
        public List<TodoItem> GetAllTodos()
        {
            List<TodoItem> todos = new();

            // IDからタスクを取得できるようにする
            Dictionary<int, TodoItem> todoDictionary = new();

            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            // タスクとタグを一度に取得
            command.CommandText = @"
        SELECT
            Todos.Id,
            Todos.Title,
            Todos.IsCompleted,
            Todos.DueDate,
            Todos.DueTime,
            Todos.Priority,
            Todos.ParentId,
            Todos.ListId,
            Todos.IsFavorite,
            Todos.SortOrder,
            Tags.Id,
            Tags.Name,
            Tags.Color,
            Tags.SortOrder
        FROM Todos
        LEFT JOIN TodoTags
            ON Todos.Id = TodoTags.TodoId
        LEFT JOIN Tags
            ON TodoTags.TagId = Tags.Id
        ORDER BY
            Todos.Id ASC,
            Tags.SortOrder ASC,
            Tags.Id ASC;
    ";

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                int todoId = reader.GetInt32(0);

                // 初めて取得するタスクの場合
                if (!todoDictionary.TryGetValue(
                    todoId,
                    out TodoItem? todo))
                {
                    todo = new TodoItem
                    {
                        Id = todoId,
                        Title = reader.GetString(1),
                        IsCompleted = reader.GetBoolean(2),

                        DueDate = reader.IsDBNull(3)
                            ? null
                            : DateTime.ParseExact(
                                reader.GetString(3),
                                "yyyy-MM-dd",
                                CultureInfo.InvariantCulture),

                        DueTime = reader.IsDBNull(4)
                            ? null
                            : TimeOnly.ParseExact(
                                reader.GetString(4),
                                "HH:mm",
                                CultureInfo.InvariantCulture),

                        Priority = (TodoPriority)reader.GetInt32(5),

                        ParentId = reader.IsDBNull(6)
                            ? null
                            : reader.GetInt32(6),

                        ListId = reader.IsDBNull(7)
                            ? null
                            : reader.GetInt32(7),

                        IsFavorite = reader.GetBoolean(8),

                        SortOrder = reader.GetInt32(9)
                    };

                    todoDictionary.Add(todoId, todo);
                    todos.Add(todo);
                }

                // タグが存在する場合
                if (!reader.IsDBNull(10))
                {
                    Tag tag = new Tag
                    {
                        Id = reader.GetInt32(10),
                        Name = reader.GetString(11),
                        Color = reader.GetString(12),
                        SortOrder = reader.GetInt32(13)
                    };

                    todo.Tags.Add(tag);
                }
            }

            return todos;
        }

        // 完了
        public bool UpdateTodoStatus(int id, bool isCompleted)
        {
            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                UPDATE Todos
                SET IsCompleted = $isCompleted
                WHERE Id = $id;
            ";

            command.Parameters.AddWithValue("$isCompleted", isCompleted);
            command.Parameters.AddWithValue("$id", id);

            return command.ExecuteNonQuery() == 1;
        }

    // 親タスクとサブタスクの完了状態を一括更新
        public bool UpdateTodoStatusWithChildren(
            int id,
            bool isCompleted)
        {
            using var connection = CreateConnection();
            connection.Open();

            // 一括処理の準備
            using var transaction = connection.BeginTransaction();

            try
            {
                // まず親タスクを更新
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;

                    command.CommandText = @"
                        UPDATE Todos
                        SET IsCompleted = $isCompleted
                        WHERE Id = $id;
                    ";

                    command.Parameters.AddWithValue(
                        "$isCompleted",
                        isCompleted);

                    command.Parameters.AddWithValue("$id", id);

                    // 親タスクが存在しない場合
                    if (command.ExecuteNonQuery() != 1)
                    {
                        transaction.Rollback();
                        return false;
                    }
                }

                // 次にサブタスクを更新
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;

                    command.CommandText = @"
                        UPDATE Todos
                        SET IsCompleted = $isCompleted
                        WHERE ParentId = $id;
                    ";

                    command.Parameters.AddWithValue(
                        "$isCompleted",
                        isCompleted);

                    command.Parameters.AddWithValue("$id", id);

                    command.ExecuteNonQuery();
                }

                // 全て成功したら確定
                transaction.Commit();

                return true;
            }
            catch
            {
                // エラーが発生したら元に戻す
                transaction.Rollback();
                throw;
            }
        }

    // 子タスクと親タスクの完了状態を更新
        public bool UpdateChildAndParentStatus(
            int childId,
            bool childIsCompleted,
            int parentId)
        {
            using var connection = CreateConnection();
            connection.Open();

            // 一括処理を開始
            using var transaction = connection.BeginTransaction();

            try
            {
                // ① 子タスクの状態を更新
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;

                    command.CommandText = @"
                        UPDATE Todos
                        SET IsCompleted = $isCompleted
                        WHERE Id = $id;
                    ";

                    command.Parameters.AddWithValue(
                        "$isCompleted",
                        childIsCompleted);

                    command.Parameters.AddWithValue(
                        "$id",
                        childId);

                    if (command.ExecuteNonQuery() != 1)
                    {
                        transaction.Rollback();
                        return false;
                    }
                }

                // ② 子タスクの状態から親タスクを更新
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;

                    command.CommandText = @"
                        UPDATE Todos
                        SET IsCompleted =
                            CASE
                                WHEN EXISTS
                                (
                                    SELECT 1
                                    FROM Todos
                                    WHERE ParentId = $parentId
                                    AND IsCompleted = 0
                                )
                                THEN 0
                                ELSE 1
                            END
                        WHERE Id = $parentId;
                    ";

                    command.Parameters.AddWithValue(
                        "$parentId",
                        parentId);

                    if (command.ExecuteNonQuery() != 1)
                    {
                        transaction.Rollback();
                        return false;
                    }
                }

                // ③ 全て成功したら保存
                transaction.Commit();

                return true;
            }
            catch
            {
                // 失敗した場合は元に戻す
                transaction.Rollback();
                throw;
            }
        }

    // 削除
        public bool DeleteTodo(int id)
        {
            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                DELETE FROM Todos
                WHERE Id = $id;
            ";

            command.Parameters.AddWithValue("$id", id);

            return command.ExecuteNonQuery() == 1;
        }

    // 指定したリストに所属するタスクとサブタスクを一括削除
        public bool DeleteTodosByListId(int listId)
        {
            using var connection = CreateConnection();
            connection.Open();

            // 一括削除をトランザクションで実行
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();

            command.Transaction = transaction;

            // 指定リストのタスクと、そのすべての子孫タスクを取得して削除
            command.CommandText = @"
                WITH RECURSIVE TodoTree(Id) AS
                (
                    SELECT Id
                    FROM Todos
                    WHERE ListId = $listId

                    UNION

                    SELECT child.Id
                    FROM Todos AS child
                    INNER JOIN TodoTree AS parent
                        ON child.ParentId = parent.Id
                )
                DELETE FROM Todos
                WHERE Id IN (SELECT Id FROM TodoTree);
            ";

            command.Parameters.AddWithValue("$listId", listId);

            int deletedCount = command.ExecuteNonQuery();

            transaction.Commit();

            return deletedCount > 0;
        }

        // 編集
        public bool UpdateTodoDetails(
            int id,
            string newTitle,
            DateTime? dueDate,
            TodoPriority priority,
            TimeOnly? dueTime = null,
            IEnumerable<int>? tagIds = null)
        {
            // タグIDの重複を除去
            List<int>? uniqueTagIds =
                tagIds?.Distinct().ToList();

            using var connection = CreateConnection();
            connection.Open();

            // タスク本体とタグの更新をまとめる
            using var transaction = connection.BeginTransaction();

            try
            {
                // ① タスク本体を更新
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;

                    command.CommandText = @"
                        UPDATE Todos
                        SET Title = $title,
                            DueDate = $dueDate,
                            DueTime = $dueTime,
                            Priority = $priority
                        WHERE Id = $id;
                    ";

                    command.Parameters.AddWithValue("$title", newTitle);

                    command.Parameters.AddWithValue(
                        "$dueDate",
                        dueDate.HasValue
                            ? dueDate.Value.ToString("yyyy-MM-dd")
                            : DBNull.Value);

                    command.Parameters.AddWithValue(
                        "$dueTime",
                        dueTime.HasValue
                            ? dueTime.Value.ToString(
                                "HH:mm",
                                CultureInfo.InvariantCulture)
                            : DBNull.Value);

                    command.Parameters.AddWithValue(
                        "$priority",
                        (int)priority);

                    command.Parameters.AddWithValue("$id", id);

                    // 対象のタスクが存在しない場合
                    if (command.ExecuteNonQuery() != 1)
                    {
                        transaction.Rollback();
                        return false;
                    }
                }

                // ② タグが指定されている場合は紐づけを更新
                if (uniqueTagIds != null)
                {
                    // 既存のタグを削除
                    using (var deleteCommand = connection.CreateCommand())
                    {
                        deleteCommand.Transaction = transaction;

                        deleteCommand.CommandText = @"
                    DELETE FROM TodoTags
                    WHERE TodoId = $todoId;
                ";

                        deleteCommand.Parameters.AddWithValue(
                            "$todoId", id);

                        deleteCommand.ExecuteNonQuery();
                    }

                    // 新しいタグを登録
                    foreach (int tagId in uniqueTagIds)
                    {
                        using var insertCommand = connection.CreateCommand();

                        insertCommand.Transaction = transaction;

                        insertCommand.CommandText = @"
                    INSERT INTO TodoTags(TodoId, TagId)
                    VALUES ($todoId, $tagId);
                ";

                        insertCommand.Parameters.AddWithValue(
                            "$todoId", id);

                        insertCommand.Parameters.AddWithValue(
                            "$tagId", tagId);

                        insertCommand.ExecuteNonQuery();
                    }
                }

                // ③ 全て成功したら確定
                transaction.Commit();

                return true;
            }
            catch
            {
                // 失敗した場合は全て取り消す
                transaction.Rollback();

                throw;
            }
        }

        // 検索
        public List<TodoItem> SearchTodos(string keyword)
        {
            List<TodoItem> todos = new();

            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                 SELECT Id, Title, IsCompleted, DueDate, DueTime, Priority, 
                    ParentId, ListId
                 FROM Todos
                 WHERE Title LIKE $keyword ESCAPE '\';
            ";

            string escapedKeyword = keyword
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_");

            command.Parameters.AddWithValue(
                "$keyword",
                "%" + escapedKeyword + "%");

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                TodoItem todo = new TodoItem
                {
                    Id = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    IsCompleted = reader.GetBoolean(2),

                    // nullかどうかを確認 → 時間を文字列で取得
                    DueDate = reader.IsDBNull(3)
                        ? null
                        : DateTime.ParseExact(
                            reader.GetString(3),
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture),

                    // 時刻
                    DueTime = reader.IsDBNull(4)
                        ? null
                        : TimeOnly.ParseExact(
                            reader.GetString(4),
                            "HH:mm",
                            CultureInfo.InvariantCulture),

                    Priority = (TodoPriority)reader.GetInt32(5),

                    ParentId = reader.IsDBNull(6)
                        ? null
                        : reader.GetInt32(6),

                    // 所属リストID
                    ListId = reader.IsDBNull(7)
                        ? null
                        : reader.GetInt32(7)
                };

                todos.Add(todo);
            }

            return todos;
        }

    // タスクの並び順をまとめて更新
        public void UpdateTodoSortOrders(List<TodoItem> todos)
        {
            // DBに接続
            using var connection = CreateConnection();
            connection.Open();

            // トランザクションを開始
            using var transaction = connection.BeginTransaction();

            try
            {
                // タスクを順番に更新
                for (int i = 0; i < todos.Count; i++)
                {
                    using var command = connection.CreateCommand();

                    command.Transaction = transaction;

                    command.CommandText = @"
                        UPDATE Todos
                        SET SortOrder = $sortOrder
                        WHERE Id = $id;
                    ";

                    // 新しい順番
                    command.Parameters.AddWithValue(
                        "$sortOrder",
                        i);

                    // タスクID
                    command.Parameters.AddWithValue(
                        "$id",
                        todos[i].Id);

                    // 更新
                    int updated = command.ExecuteNonQuery();

                    if (updated != 1)
                    {
                        throw new InvalidOperationException(
                            $"タスクID {todos[i].Id} の並び順を更新できませんでした。");
                    }
                }

                // すべて成功したら保存
                transaction.Commit();
            }
            catch
            {
                // 失敗した場合はすべて取り消す
                transaction.Rollback();

                throw;
            }
        }


/// バックアップまとめ(作成、復元)
    // 作成
        public string BackupDatabase()
        {
            string backupDirectory = Path.Combine(
                Path.GetDirectoryName(_databasePath)!,
                "Backups");

            Directory.CreateDirectory(backupDirectory);

            // バックアップファイル名に識別子を含めて重複を防止
            string fileName =
                $"todos_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.db";

            string backupPath = Path.Combine(
                backupDirectory, 
                fileName);

            // 参照元の接続
            using var sourceConnection = CreateConnection();
            sourceConnection.Open();

            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = backupPath
            };

            // 作成先の接続
            using var destinationConnection =
                new SqliteConnection(builder.ToString());

            destinationConnection.Open();

            sourceConnection.BackupDatabase(destinationConnection);

            return backupPath;
        }

    // 復元
        public void RestoreDatabase(string backupPath)
        {
            // 参照元の入力エラー
            if (string.IsNullOrWhiteSpace(backupPath))
            {
                throw new ArgumentException("バックアップファイルパスが指定されていません。",
                    nameof(backupPath));
            }

            if (!File.Exists(backupPath))
            {
                throw new FileNotFoundException("バックアップファイルが見当たりません。", backupPath);
            }

            // 接続準備
            string fullBackupPath = Path.GetFullPath(backupPath);
            string fullDatabasePath = Path.GetFullPath(_databasePath);

            if (string.Equals(
                fullBackupPath, 
                fullDatabasePath,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("現在のデータベース自体は復元元に指定できません",
                    nameof(backupPath));
            }

            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = fullBackupPath
            };

            using var sourceConnection = new SqliteConnection(builder.ToString());
            sourceConnection.Open();

            // バックアップの正常性を確認
            using var checkCommand = sourceConnection.CreateCommand();

            checkCommand.CommandText = "PRAGMA integrity_check;";

            string checkResult = checkCommand.ExecuteScalar()?.ToString() ?? "";

            if (checkResult != "ok")
            {
                throw new InvalidDataException("バックアップファイルが破損しています。");
            }

            // 必要なテーブルと列が存在するか確認
            ValidateBackupSchema(sourceConnection);

            // 現在のバックアップ作成
            BackupDatabase();

            // 参照元の復元
            using var destinationConnection = CreateConnection();
            destinationConnection.Open();

            sourceConnection.BackupDatabase(destinationConnection);
        }


        // バックアップのテーブル構造を検証
        private void ValidateBackupSchema(
            SqliteConnection connection)
        {
            // アプリに必要なテーブルとカラム
            var requiredColumns = new Dictionary<string, string[]>
            {
                ["Todos"] = new[]
                {
                "Id",
                "Title",
                "IsCompleted",
                "DueDate",
                "DueTime",
                "Priority",
                "SortOrder",
                "ParentId",
                "ListId",
                "IsFavorite"
            },

                ["Tags"] = new[]
                {
                "Id",
                "Name",
                "Color",
                "SortOrder"
            },

                ["TodoTags"] = new[]
                {
                "TodoId",
                "TagId"
            },

                ["TodoLists"] = new[]
                {
                "Id",
                "Name",
                "Emoji",
                "SortOrder"
            }
            };

            // テーブルごとに確認
            foreach (var table in requiredColumns)
            {
                HashSet<string> existingColumns =
                    new(StringComparer.OrdinalIgnoreCase);

                using var command = connection.CreateCommand();

                command.CommandText =
                    $"PRAGMA table_info({table.Key});";

                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        // 実際に存在するカラム名を取得
                        existingColumns.Add(reader.GetString(1));
                    }
                }

                // テーブルが存在しない場合
                if (existingColumns.Count == 0)
                {
                    throw new InvalidDataException(
                        $"必要なテーブル「{table.Key}」がありません。");
                }

                // 不足しているカラムを調べる
                string[] missingColumns = table.Value
                    .Where(column =>
                        !existingColumns.Contains(column))
                    .ToArray();

                // カラムが不足している場合
                if (missingColumns.Length > 0)
                {
                    throw new InvalidDataException(
                        $"「{table.Key}」テーブルに必要なカラムがありません: " +
                        string.Join(", ", missingColumns));
                }
            }
        }


/// タグ用操作
    // タグの追加
        public int InsertTag(
            string name,
            string color = "#2563EB")
        {
            // タグ名の空欄チェック
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException(
                    "タグ名を入力してください。",
                    nameof(name));
            }

            // 色の形式を確認
            if (string.IsNullOrWhiteSpace(color) ||
                color.Length != 7 ||
                color[0] != '#' ||
                !color.Skip(1).All(Uri.IsHexDigit))
            {
                throw new ArgumentException(
                    "色は #RRGGBB 形式で指定してください。",
                    nameof(color));
            }

            name = name.Trim();

            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                INSERT INTO Tags(Name, Color, SortOrder)
                VALUES (
                    $name,
                    $color,
                    COALESCE(
                        (SELECT MAX(SortOrder) + 1 FROM Tags),
                        0
                    )
                )
                ON CONFLICT(Name) DO NOTHING;

                SELECT Id
                FROM Tags
                WHERE Name = $name COLLATE NOCASE;
            ";

            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$color", color);

            return Convert.ToInt32(command.ExecuteScalar());
        }

    // すべてのタグを取得
        public List<Tag> GetAllTags()
        {
            List<Tag> tags = new();

            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT Id, Name, Color, SortOrder
                FROM Tags
                ORDER BY SortOrder ASC, Id ASC;
            ";

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                Tag tag = new Tag
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Color = reader.GetString(2),
                    SortOrder = reader.GetInt32(3)
                };

                tags.Add(tag);
            }

            return tags;
        }

    // 指定したタスクのタグを取得
        public List<Tag> GetTagsForTodo(int todoId)
        {
            List<Tag> tags = new();

            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT Tags.Id, Tags.Name, Tags.Color, Tags.SortOrder
                FROM Tags
                INNER JOIN TodoTags
                ON Tags.Id = TodoTags.TagId
                WHERE TodoTags.TodoId = $todoId
                ORDER BY Tags.SortOrder ASC, Tags.Id ASC;
            ";

            command.Parameters.AddWithValue("$todoId", todoId);

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                Tag tag = new Tag
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Color = reader.GetString(2),
                    SortOrder = reader.GetInt32(3)
                };

                tags.Add(tag);
            }

            return tags;
        }

    // タグの削除
        public bool DeleteTag(int id)
        {
            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                DELETE FROM Tags
                WHERE Id = $id;
            ";

            command.Parameters.AddWithValue("$id", id);

            return command.ExecuteNonQuery() == 1;
        }

    // タスクに付けるタグを更新
        public void SetTodoTags(
            int todoId,
            IEnumerable<int> tagIds)
        {
            ArgumentNullException.ThrowIfNull(tagIds);

            // 重複するIDを除去
            var uniqueTagIds = tagIds.Distinct().ToList();

            using var connection = CreateConnection();
            connection.Open();

            using var transaction = connection.BeginTransaction();

            try
            {
                // 既存の紐づけを削除
                using (var deleteCommand = connection.CreateCommand())
                {
                    deleteCommand.Transaction = transaction;

                    deleteCommand.CommandText = @"
                        DELETE FROM TodoTags
                        WHERE TodoId = $todoId;
                    ";

                    deleteCommand.Parameters.AddWithValue(
                        "$todoId", todoId);

                    deleteCommand.ExecuteNonQuery();
                }

                // 新しいタグを登録
                foreach (int tagId in uniqueTagIds)
                {
                    using var insertCommand = connection.CreateCommand();

                    insertCommand.Transaction = transaction;

                    insertCommand.CommandText = @"
                        INSERT INTO TodoTags(TodoId, TagId)
                        VALUES ($todoId, $tagId);
                    ";

                    insertCommand.Parameters.AddWithValue(
                        "$todoId", todoId);

                    insertCommand.Parameters.AddWithValue(
                        "$tagId", tagId);

                    insertCommand.ExecuteNonQuery();
                }

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

    // タグの色を更新
        public bool UpdateTagColor(int id, string color)
        {
            // 色の形式を確認
            if (string.IsNullOrWhiteSpace(color) ||
                color.Length != 7 ||
                color[0] != '#' ||
                !color.Skip(1).All(Uri.IsHexDigit))
            {
                throw new ArgumentException(
                    "色は #RRGGBB 形式で指定してください。",
                    nameof(color));
            }

            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                UPDATE Tags
                SET Color = $color
                WHERE Id = $id;
            ";

            command.Parameters.AddWithValue("$color", color);
            command.Parameters.AddWithValue("$id", id);

            return command.ExecuteNonQuery() == 1;
        }

    // タグ名を更新
        public bool UpdateTagName(int id, string name)
        {
            // 空欄チェック
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException(
                    "タグ名を入力してください。",
                    nameof(name));
            }

            // 前後の空白を削除
            name = name.Trim();

            using var connection = CreateConnection();
            connection.Open();

            // 同じ名前のタグが存在しないか確認
            using (var checkCommand = connection.CreateCommand())
            {
                checkCommand.CommandText = @"
                    SELECT COUNT(*)
                    FROM Tags
                    WHERE Name = $name COLLATE NOCASE
                        AND Id != $id;
                ";

                checkCommand.Parameters.AddWithValue("$name", name);
                checkCommand.Parameters.AddWithValue("$id", id);

                long count = (long)checkCommand.ExecuteScalar()!;

                if (count > 0)
                {
                    throw new InvalidOperationException(
                        "同じ名前のタグが既に存在します。");
                }
            }

            // タグ名を更新
            using var command = connection.CreateCommand();

            command.CommandText = @"
                UPDATE Tags
                SET Name = $name
                WHERE Id = $id;
            ";

            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$id", id);

            return command.ExecuteNonQuery() == 1;
        }

    // タグの並び順をまとめて更新
        public void UpdateTagSortOrders(List<Tag> tags)
        {
            // DBに接続
            using var connection = CreateConnection();
            connection.Open();

            // トランザクションを開始
            using var transaction = connection.BeginTransaction();

            try
            {
                // タグを順番に更新
                for (int i = 0; i < tags.Count; i++)
                {
                    using var command = connection.CreateCommand();

                    command.Transaction = transaction;

                    command.CommandText = @"
                        UPDATE Tags
                        SET SortOrder = $sortOrder
                        WHERE Id = $id;
                    ";

                    // 新しい順番
                    command.Parameters.AddWithValue(
                        "$sortOrder",
                        i);

                    // タグID
                    command.Parameters.AddWithValue(
                        "$id",
                        tags[i].Id);

                    // 更新
                    int updated = command.ExecuteNonQuery();

                    if (updated != 1)
                    {
                        throw new InvalidOperationException(
                            $"タグID {tags[i].Id} の並び順を更新できませんでした。");
                    }
                }

                // すべて成功したら保存
                transaction.Commit();
            }
            catch
            {
                // 失敗した場合はすべて取り消す
                transaction.Rollback();

                throw;
            }
        }


/// リスト用操作
        // リストの追加
        public int InsertTodoList(
            string name,
            string emoji = "")
        {
            // 空欄チェック
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException(
                    "リスト名を入力してください。",
                    nameof(name));
            }

            // 前後の空白を削除
            name = name.Trim();

            using var connection = CreateConnection();
            connection.Open();

            // 同じ名前のリストが存在しないか確認
            using (var checkCommand = connection.CreateCommand())
            {
                checkCommand.CommandText = @"
                    SELECT COUNT(*)
                    FROM TodoLists
                    WHERE Name = $name COLLATE NOCASE;
                ";

                checkCommand.Parameters.AddWithValue("$name", name);

                long count = (long)checkCommand.ExecuteScalar()!;

                if (count > 0)
                {
                    throw new InvalidOperationException(
                        "同じ名前のリストが既に存在します。");
                }
            }

            // リストを追加
            using var command = connection.CreateCommand();

            command.CommandText = @"
                INSERT INTO TodoLists(Name, Emoji, SortOrder)
                VALUES (
                    $name,
                    $emoji,
                    COALESCE(
                        (SELECT MAX(SortOrder) + 1 FROM TodoLists),
                        0
                    )
                );

                SELECT last_insert_rowid();
            ";

            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$emoji", emoji);

            long id = (long)command.ExecuteScalar()!;

            return checked((int)id);
        }

    // すべてのリストを取得
        public List<TodoList> GetAllTodoLists()
        {
            List<TodoList> lists = new();

            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT Id, Name, Emoji, SortOrder
                FROM TodoLists
                ORDER BY SortOrder ASC, Id ASC;
            ";

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                TodoList todoList = new TodoList
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Emoji = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    SortOrder = reader.GetInt32(3)
                };

                lists.Add(todoList);
            }

            return lists;
        }

    // リスト名を更新
        public bool UpdateTodoListName(
            int id,
            string name,
            string? emoji = null)
        {
            // 空欄チェック
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException(
                    "リスト名を入力してください。",
                    nameof(name));
            }

            // 前後の空白を削除
            name = name.Trim();

            using var connection = CreateConnection();
            connection.Open();

            // 同じ名前のリストが存在しないか確認
            using (var checkCommand = connection.CreateCommand())
            {
                checkCommand.CommandText = @"
                    SELECT COUNT(*)
                    FROM TodoLists
                    WHERE Name = $name COLLATE NOCASE
                        AND Id != $id;
                ";

                checkCommand.Parameters.AddWithValue("$name", name);
                checkCommand.Parameters.AddWithValue("$id", id);

                long count = (long)checkCommand.ExecuteScalar()!;

                if (count > 0)
                {
                    throw new InvalidOperationException(
                        "同じ名前のリストが既に存在します。");
                }
            }

            // リスト名を更新
            using var command = connection.CreateCommand();

            command.CommandText = @"
                UPDATE TodoLists
                SET Name = $name,
                Emoji = CASE
                    WHEN $emoji IS NULL THEN Emoji
                    ELSE $emoji
                END

                WHERE Id = $id
            ";

            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue(
                "$emoji",
                emoji is null ? DBNull.Value : emoji);
            command.Parameters.AddWithValue("$id", id);

            return command.ExecuteNonQuery() == 1;
        }

    // リストの削除
        public bool DeleteTodoList(int id)
        {
            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                DELETE FROM TodoLists
                WHERE Id = $id;
            ";

            command.Parameters.AddWithValue("$id", id);

            return command.ExecuteNonQuery() == 1;
        }

        // タスクとサブタスクの所属リストを変更
        public bool UpdateTodoListIdWithChildren(
            int id,
            int? listId,
            int sortOrder)
        {
            using var connection = CreateConnection();
            connection.Open();

            // 一括更新の準備
            using var transaction = connection.BeginTransaction();

            try
            {
                // 親タスクの所属リストを変更
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;

                    command.CommandText = @"
                        UPDATE Todos
                        SET
                            ListId = $listId,
                            SortOrder = $sortOrder
                        WHERE Id = $id
                            AND ParentId IS NULL;
                    ";

                    // リストIDを設定
                    command.Parameters.AddWithValue(
                        "$listId",
                        listId.HasValue
                            ? listId.Value
                            : DBNull.Value);

                    command.Parameters.AddWithValue("$id", id);

                    command.Parameters.AddWithValue(
                        "$sortOrder",
                        sortOrder);

                    // 対象の親タスクが存在しない場合
                    if (command.ExecuteNonQuery() != 1)
                    {
                        transaction.Rollback();
                        return false;
                    }
                }

                // サブタスクの所属リストも変更
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;

                    command.CommandText = @"
                        UPDATE Todos
                        SET ListId = $listId
                        WHERE ParentId = $id;
                    ";

                    command.Parameters.AddWithValue(
                        "$listId",
                        listId.HasValue
                            ? listId.Value
                            : DBNull.Value);

                    command.Parameters.AddWithValue("$id", id);

                    command.ExecuteNonQuery();
                }

                // 両方の更新が成功したら確定
                transaction.Commit();

                return true;
            }
            catch
            {
                // エラーが発生したら元に戻す
                transaction.Rollback();
                throw;
            }
        }

        // リストの並び順をまとめて更新
        public void UpdateTodoListSortOrders(List<TodoList> lists)
        {
            // DBに接続
            using var connection = CreateConnection();
            connection.Open();

            // トランザクションを開始
            using var transaction = connection.BeginTransaction();

            try
            {
                // リストを順番に更新
                for (int i = 0; i < lists.Count; i++)
                {
                    using var command = connection.CreateCommand();

                    command.Transaction = transaction;

                    command.CommandText = @"
                        UPDATE TodoLists
                        SET SortOrder = $sortOrder
                        WHERE Id = $id;
                    ";

                    // 新しい順番
                    command.Parameters.AddWithValue(
                        "$sortOrder",
                        i);

                    // リストID
                    command.Parameters.AddWithValue(
                        "$id",
                        lists[i].Id);

                    // 更新
                    int updated = command.ExecuteNonQuery();

                    if (updated != 1)
                    {
                        throw new InvalidOperationException(
                            $"リストID {lists[i].Id} の並び順を更新できませんでした。");
                    }
                }

                // すべて成功したら保存
                transaction.Commit();
            }
            catch
            {
                // 失敗した場合はすべて取り消す
                transaction.Rollback();

                throw;
            }
        }


/// その他まとめ
    // データベースの保存先表示
        public string ShowSavePath()
        {
            return _databasePath;
        }

    // 重複チェック
        public bool ExistsTodoTitle(string title, int excludeId = 0)
        {
            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT EXISTS (
                    SELECT 1
                    FROM Todos
                    WHERE Title = $title COLLATE NOCASE
                        AND Id != $excludeId
                );
            ";

            command.Parameters.AddWithValue("$title", title);
            command.Parameters.AddWithValue("$excludeId", excludeId);

            long result = (long)command.ExecuteScalar()!;

            return result == 1;
        }

    // お気に入り状態を更新
        public bool UpdateTodoFavorite(int id, bool isFavorite)
        {
            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                UPDATE Todos
                SET IsFavorite = $isFavorite
                WHERE Id = $id;
            ";

            command.Parameters.AddWithValue("$isFavorite", isFavorite);
            command.Parameters.AddWithValue("$id", id);

            return command.ExecuteNonQuery() == 1;
        }
    }
}