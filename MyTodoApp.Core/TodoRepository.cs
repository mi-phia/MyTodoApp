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

        // 接続準備
        private SqliteConnection CreateConnection()
        {
            return new SqliteConnection(_connectionString);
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
                // テーブル・インデックスの作成
                CreateTodoTable(connection, transaction);
                CreateTodoIndex(connection, transaction);

                // タグ用テーブルの作成
                CreateTagTables(connection, transaction);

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
                    Priority INTEGER NOT NULL DEFAULT 2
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
                    Name TEXT NOT NULL COLLATE NOCASE UNIQUE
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

        /// 操作メソッドまとめ(追加、獲得、完了、削除、編集、検索)
        // 追加
        public int InsertTodo(
            string title,
            DateTime? dueDate = null,
            TodoPriority priority = TodoPriority.Medium)
        {
            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                INSERT INTO Todos(Title, IsCompleted, DueDate, Priority)
                VALUES ($title, $isCompleted, $dueDate, $priority);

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

            command.Parameters.AddWithValue("$priority", (int)priority);

            long id = (long)command.ExecuteScalar()!;

            return checked((int)id);
        }

        // リストの獲得(同期の準備)
        public List<TodoItem> GetAllTodos()
        {
            List<TodoItem> todos = new();

            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
        SELECT Id, Title, IsCompleted, DueDate, Priority
        FROM Todos
        ORDER BY Id ASC;
    ";

            // タスクを取得
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    TodoItem todo = new TodoItem
                    {
                        Id = reader.GetInt32(0),
                        Title = reader.GetString(1),
                        IsCompleted = reader.GetBoolean(2),

                        DueDate = reader.IsDBNull(3)
                            ? null
                            : DateTime.ParseExact(
                                reader.GetString(3),
                                "yyyy-MM-dd",
                                CultureInfo.InvariantCulture),

                        Priority = (TodoPriority)reader.GetInt32(4)
                    };

                    todos.Add(todo);
                }
            }

            // 各タスクに付いているタグを取得
            foreach (TodoItem todo in todos)
            {
                List<Tag> tags = GetTagsForTodo(todo.Id);

                foreach (Tag tag in tags)
                {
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

        // 編集
        public bool UpdateTodoDetails(
            int id,
            string newTitle,
            DateTime? dueDate,
            TodoPriority priority)
        {
            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                UPDATE Todos
                SET Title = $title,
                    DueDate = $dueDate,
                    Priority = $priority
                WHERE Id = $id;
             ";

            command.Parameters.AddWithValue("$title", newTitle);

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

            command.Parameters.AddWithValue("$priority", (int)priority);
            command.Parameters.AddWithValue("$id", id);

            return command.ExecuteNonQuery() == 1;
        }

        // 検索
        public List<TodoItem> SearchTodos(string keyword)
        {
            List<TodoItem> todos = new();

            using var connection = CreateConnection();
            connection.Open();

            using var command = connection.CreateCommand();

            command.CommandText = @"
                 SELECT Id, Title, IsCompleted, DueDate, Priority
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

                    Priority = (TodoPriority)reader.GetInt32(4)
                };

                todos.Add(todo);
            }

            return todos;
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
            using var schemaCommand = sourceConnection.CreateCommand();

            schemaCommand.CommandText = @"
                SELECT Id, Title, IsCompleted, DueDate, Priority
                FROM Todos
                LIMIT 0;
            ";

            schemaCommand.ExecuteNonQuery();

            string schemaResult = checkCommand.ExecuteScalar()?.ToString() ?? "";

            if (schemaResult != "ok")
            {
                throw new InvalidDataException("テーブルの構造に問題があります。");
            }

            // 現在のバックアップ作成
            BackupDatabase();

            // 参照元の復元
            using var destinationConnection = CreateConnection();
            destinationConnection.Open();

            sourceConnection.BackupDatabase(destinationConnection);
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

/// タグ用操作
        // タグの追加
        public int InsertTag(string name)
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

            using var command = connection.CreateCommand();

            command.CommandText = @"
                INSERT INTO Tags(Name)
                VALUES ($name)
                ON CONFLICT(Name) DO NOTHING;

                SELECT Id
                FROM Tags
                WHERE Name = $name COLLATE NOCASE;
            ";

            command.Parameters.AddWithValue("$name", name);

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
                SELECT Id, Name
                FROM Tags
                ORDER BY Name COLLATE NOCASE;
            ";

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                Tag tag = new Tag
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1)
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
                SELECT Tags.Id, Tags.Name
                FROM Tags
                INNER JOIN TodoTags
                ON Tags.Id = TodoTags.TagId
                WHERE TodoTags.TodoId = $todoId
                ORDER BY Tags.Id;
            ";

            command.Parameters.AddWithValue("$todoId", todoId);

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                Tag tag = new Tag
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1)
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
    }
}