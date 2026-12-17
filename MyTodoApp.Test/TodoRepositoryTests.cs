using Microsoft.Data.Sqlite;
using MyTodoApp;
using Xunit;

namespace MyTodoApp.Test
{
    public class TodoRepositoryTests
    {
// 追加
        // 期日や優先度を設定して追加する
        [Fact]
        public void InsertTodo_ShouldSaveAllProperties()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 期日・優先度付きで登録
            DateTime dueDate = new DateTime(2026, 12, 31);
            int id = repository.InsertTodo("期限付きタスク", dueDate, TodoPriority.High);

            // 登録したタスクを取得
            var todo = repository.GetAllTodos().Single(t => t.Id == id);

            // 登録結果を確認
            Assert.Equal("期限付きタスク", todo.Title);
            Assert.False(todo.IsCompleted);
            Assert.Equal(dueDate, todo.DueDate);
            Assert.Equal(TodoPriority.High, todo.Priority);
        }

        // 期日・優先度を省略して追加する
        [Fact]
        public void InsertTodo_WithoutOptionalArguments_ShouldUseDefaultValues()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タイトルだけ指定して登録
            int id = repository.InsertTodo("買い物");

            // 登録したタスクを取得
            var todo = repository.GetAllTodos().Single(t => t.Id == id);

            // 初期値を確認
            Assert.False(todo.IsCompleted);
            Assert.Null(todo.DueDate);
            Assert.Equal(TodoPriority.Medium, todo.Priority);
        }

        // 登録したIDを確認する
        [Fact]
        public void InsertTodo_ShouldReturnInsertedTodoId()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを2件登録
            int firstId = repository.InsertTodo("買い物");
            int secondId = repository.InsertTodo("掃除");

            // それぞれのIDを確認
            Assert.Equal(1, firstId);
            Assert.Equal(2, secondId);
        }

        // 重複するタイトルでも登録できることを確認
        [Fact]
        public void InsertTodo_ShouldAllowDuplicateTitles()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 同じ名前のタスクを2件登録
            int firstId = repository.InsertTodo("買い物");
            int secondId = repository.InsertTodo("買い物");

            // 異なるIDが割り当てられていることを確認
            Assert.NotEqual(firstId, secondId);

            // 2件とも登録されていることを確認
            var todos = repository.GetAllTodos();

            Assert.Equal(2, todos.Count);

            // 2件とも同じタイトルであることを確認
            Assert.All(todos, todo =>
                Assert.Equal("買い物", todo.Title));
        }

// 完了
        // タスクの完了状態を更新する
        [Fact]
        public void UpdateTodoStatus_ShouldUpdateStatus()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            int id = repository.InsertTodo("買い物");

            // 完了状態に更新
            bool result = repository.UpdateTodoStatus(id, true);

            // 更新結果を確認
            var todo = repository.GetAllTodos().Single(t => t.Id == id);

            Assert.True(result);
            Assert.True(todo.IsCompleted);
        }

        // 存在しないIDを更新できないことを確認する
        // IDにはintしか入らないので、空白や文字列の入力テストは後述
        [Fact]
        public void UpdateTodoStatus_ShouldReturnFalse_WhenTodoDoesNotExist()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 存在しないIDを指定して更新
            bool result = repository.UpdateTodoStatus(999, true);

            // 更新されないことを確認
            Assert.False(result);
        }

// 削除
        // タスクを削除してみる
        [Fact]
        public void DeleteTodo_ShouldDeleteTodo()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            int id = repository.InsertTodo("買い物");

            // タスクを削除
            bool result = repository.DeleteTodo(id);

            // 削除結果を確認
            Assert.True(result);
            Assert.Empty(repository.GetAllTodos());
        }

        // 存在しないタスクを削除できないことを確認する
        [Fact]
        public void DeleteTodo_ShouldReturnFalse_WhenTodoDoesNotExist()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 存在しないIDを指定して削除
            bool result = repository.DeleteTodo(999);

            // 削除されないことを確認
            Assert.False(result);
        }

        // リスト内のタスクとサブタスクをすべて削除できる
        [Fact]
        public void DeleteTodosByListId_ShouldDeleteOnlySelectedListTasks()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 2つのリストを作成
            int targetListId = repository.InsertTodoList("仕事");
            int otherListId = repository.InsertTodoList("個人");

            // 削除対象リストに親・子・孫タスクを登録
            int parentId = repository.InsertTodo(
                "親タスク",
                listId: targetListId);

            int childId = repository.InsertTodo(
                "子タスク",
                parentId: parentId,
                listId: targetListId);

            repository.InsertTodo(
                "孫タスク",
                parentId: childId,
                listId: targetListId);

            // 別のリストのタスク
            repository.InsertTodo(
                "個人のタスク",
                listId: otherListId);

            // 通常一覧のタスク
            repository.InsertTodo("通常のタスク");

            // 仕事リストのタスクをすべて削除
            bool result = repository.DeleteTodosByListId(targetListId);

            // 削除に成功したことを確認
            Assert.True(result);

            // 残っているタスクを取得
            var remainingTodos = repository.GetAllTodos();

            // 別リストと通常一覧の2件だけ残る
            Assert.Equal(2, remainingTodos.Count);

            Assert.Contains(
                remainingTodos,
                todo => todo.Title == "個人のタスク");

            Assert.Contains(
                remainingTodos,
                todo => todo.Title == "通常のタスク");
        }

        // タスクが存在しないリストではfalseを返す
        [Fact]
        public void DeleteTodosByListId_ShouldReturnFalse_WhenListIsEmpty()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 空のリストを作成
            int listId = repository.InsertTodoList("空のリスト");

            // 削除を実行
            bool result = repository.DeleteTodosByListId(listId);

            // falseが返ることを確認
            Assert.False(result);

            // タスクが存在しないことを確認
            Assert.Empty(repository.GetAllTodos());

            // リスト自体は残っていることを確認
            Assert.Contains(
                repository.GetAllTodoLists(),
                list => list.Id == listId);
        }

// 編集
        // タスクの詳細を更新してみる
        [Fact]
        public void UpdateTodoDetails_ShouldUpdateAllProperties()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 更新対象のタスクを登録
            int id = repository.InsertTodo("古いタスク");

            // 新しい内容に更新
            DateTime dueDate = new DateTime(2026, 12, 31);
            bool result = repository.UpdateTodoDetails(
                id, "新しいタスク", dueDate, TodoPriority.High);

            // 更新結果を確認
            var todo = repository.GetAllTodos().Single(t => t.Id == id);

            Assert.True(result);
            Assert.Equal("新しいタスク", todo.Title);
            Assert.Equal(dueDate, todo.DueDate);
            Assert.Equal(TodoPriority.High, todo.Priority);
        }

        // 存在しないIDのタスクは更新できないことを確認する
        [Fact]
        public void UpdateTodoDetails_ShouldReturnFalse_WhenTodoDoesNotExist()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 存在しないIDを指定して更新
            bool result = repository.UpdateTodoDetails(
                999, "新しいタスク", null, TodoPriority.High);

            // 更新できないことを確認
            Assert.False(result);
        }

        // 重複するタイトルでも更新できることを確認
        [Fact]
        public void UpdateTodoDetails_ShouldAllowDuplicateTitles()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 2件のタスクを登録
            int firstId = repository.InsertTodo("買い物");
            int secondId = repository.InsertTodo("掃除");

            // 2件目を1件目と同じタイトルに変更
            bool result = repository.UpdateTodoDetails(
                secondId,
                "買い物",
                null,
                TodoPriority.High);

            // 更新に成功したことを確認
            Assert.True(result);

            // 2件とも保存されていることを確認
            var todos = repository.GetAllTodos();

            Assert.Equal(2, todos.Count);

            // 1件目のタイトルを確認
            var firstTodo = todos.Single(t => t.Id == firstId);
            Assert.Equal("買い物", firstTodo.Title);

            // 2件目も同じタイトルになったことを確認
            var secondTodo = todos.Single(t => t.Id == secondId);
            Assert.Equal("買い物", secondTodo.Title);
            Assert.Equal(TodoPriority.High, secondTodo.Priority);
        }

// 検索
        // キーワードに一致するタスクを検索する
        [Fact]
        public void SearchTodos_ShouldReturnMatchingTodos()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            repository.InsertTodo("買い物");
            repository.InsertTodo("掃除");
            repository.InsertTodo("買い物リスト");

            // 「買い物」で検索
            var todos = repository.SearchTodos("買い物");

            // 検索結果を確認
            Assert.Equal(2, todos.Count);
            Assert.All(todos, todo =>
                Assert.Contains("買い物", todo.Title));
        }

        // 該当するタスクがない場合は空の結果を返す
        [Fact]
        public void SearchTodos_ShouldReturnEmpty_WhenNoMatch()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            repository.InsertTodo("買い物");
            repository.InsertTodo("掃除");

            // 該当しないキーワードで検索
            var todos = repository.SearchTodos("勉強");

            // 検索結果が空であることを確認
            Assert.Empty(todos);
        }

        // 大文字・小文字を区別せず検索できることを確認する
        [Fact]
        public void SearchTodos_ShouldIgnoreCase()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            repository.InsertTodo("Shopping");

            // 小文字で検索
            var todos = repository.SearchTodos("shopping");

            // 検索結果を確認
            Assert.Single(todos);
            Assert.Equal("Shopping", todos[0].Title);
        }

        // 検索結果にすべてのプロパティが含まれることを確認する
        [Fact]
        public void SearchTodos_ShouldReturnAllProperties()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // すべての情報を指定してタスクを登録
            DateTime dueDate = new DateTime(2026, 12, 31);
            int id = repository.InsertTodo(
                "買い物", dueDate, TodoPriority.High);

            repository.UpdateTodoStatus(id, true);

            // タスクを検索
            var todo = Assert.Single(repository.SearchTodos("買い物"));

            // すべてのプロパティを確認
            Assert.Equal(id, todo.Id);
            Assert.Equal("買い物", todo.Title);
            Assert.True(todo.IsCompleted);
            Assert.Equal(dueDate, todo.DueDate);
            Assert.Equal(TodoPriority.High, todo.Priority);
        }

        // 特殊文字を通常の文字として検索できることを確認する
        [Theory]
        [InlineData("%", "割引100%")]
        [InlineData("_", "task_list")]
        [InlineData("\\", "C:\\Todo")]
        public void SearchTodos_ShouldTreatSpecialCharactersAsLiteral(
            string keyword, string title)
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            repository.InsertTodo(title);

            // 特殊文字で検索
            var todos = repository.SearchTodos(keyword);

            // 検索結果を確認
            Assert.Single(todos);
            Assert.Equal(title, todos[0].Title);
        }

// 重複
        // 登録済みのタイトルが存在することを確認する
        [Fact]
        public void ExistsTodoTitle_ShouldReturnTrue_WhenTitleExists()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            repository.InsertTodo("買い物");

            // タイトルの存在を確認
            bool result = repository.ExistsTodoTitle("買い物");

            // 存在することを確認
            Assert.True(result);
        }

        // 未登録のタイトルは存在しないことを確認する
        [Fact]
        public void ExistsTodoTitle_ShouldReturnFalse_WhenTitleDoesNotExist()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 別のタスクを登録
            repository.InsertTodo("買い物");

            // 未登録のタイトルを確認
            bool result = repository.ExistsTodoTitle("掃除");

            // 存在しないことを確認
            Assert.False(result);
        }

        // 指定したIDのタスクを重複チェックから除外する
        [Fact]
        public void ExistsTodoTitle_ShouldIgnoreExcludedId()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            int id = repository.InsertTodo("買い物");

            // 自分自身のIDを除外して確認
            bool result = repository.ExistsTodoTitle("買い物", id);

            // 重複扱いにならないことを確認
            Assert.False(result);
        }

        // 大文字・小文字を区別せず重複を確認する
        [Fact]
        public void ExistsTodoTitle_ShouldIgnoreCase()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            repository.InsertTodo("Shopping");

            // 小文字で重複確認
            bool result = repository.ExistsTodoTitle("shopping");

            // 重複していることを確認
            Assert.True(result);
        }

// 表示
        // タスクがない場合は空のリストを返す
        [Fact]
        public void GetAllTodos_ShouldReturnEmpty_WhenNoTodosExist()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // すべてのタスクを取得
            var todos = repository.GetAllTodos();

            // 結果が空であることを確認
            Assert.Empty(todos);
        }

        // 登録したすべてのタスクを取得する
        [Fact]
        public void GetAllTodos_ShouldReturnAllTodos()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            repository.InsertTodo("買い物");
            repository.InsertTodo("掃除");
            repository.InsertTodo("勉強");

            // すべてのタスクを取得
            var todos = repository.GetAllTodos();

            // 取得結果を確認
            Assert.Equal(3, todos.Count);
            Assert.Equal(
                new[] { "買い物", "掃除", "勉強" },
                todos.Select(t => t.Title));
        }

        // 取得したタスクのすべてのプロパティを確認する
        [Fact]
        public void GetAllTodos_ShouldReturnAllProperties()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            DateTime dueDate = new DateTime(2026, 12, 31);
            int id = repository.InsertTodo(
                "買い物", dueDate, TodoPriority.High);

            repository.UpdateTodoStatus(id, true);

            // タスクを取得
            var todo = Assert.Single(repository.GetAllTodos());

            // すべてのプロパティを確認
            Assert.Equal(id, todo.Id);
            Assert.Equal("買い物", todo.Title);
            Assert.True(todo.IsCompleted);
            Assert.Equal(dueDate, todo.DueDate);
            Assert.Equal(TodoPriority.High, todo.Priority);
        }

        // 完了状態が正しく取得できることを確認する
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void GetAllTodos_ShouldReturnCorrectStatus(bool isCompleted)
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            int id = repository.InsertTodo("買い物");

            // 完了状態を設定
            repository.UpdateTodoStatus(id, isCompleted);

            // 登録したタスクを取得
            var todo = Assert.Single(repository.GetAllTodos());

            // 完了状態を確認
            Assert.Equal(isCompleted, todo.IsCompleted);
        }

        // 期日が未設定の場合も正しく取得できることを確認する
        [Fact]
        public void GetAllTodos_ShouldReturnNullDueDate()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 期日を指定せず登録
            int id = repository.InsertTodo("買い物");

            // 登録したタスクを取得
            var todo = Assert.Single(repository.GetAllTodos());

            // 期日が未設定であることを確認
            Assert.Equal(id, todo.Id);
            Assert.Null(todo.DueDate);
        }

        // 指定した優先度が正しく取得できることを確認する
        [Theory]
        [InlineData(TodoPriority.Low)]
        [InlineData(TodoPriority.Medium)]
        [InlineData(TodoPriority.High)]
        public void GetAllTodos_ShouldReturnCorrectPriority(TodoPriority priority)
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 優先度を指定して登録
            repository.InsertTodo("買い物", null, priority);

            // 登録したタスクを取得
            var todo = Assert.Single(repository.GetAllTodos());

            // 優先度を確認
            Assert.Equal(priority, todo.Priority);
        }

// バックアップ
        // バックアップが作成され、データも保存されることを確認する
        [Fact]
        public void BackupDatabase_ShouldCreateBackupWithData()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            repository.InsertTodo("C#の勉強");

            // バックアップを作成
            string backupPath = repository.BackupDatabase();

            try
            {
                // バックアップの存在を確認
                Assert.True(File.Exists(backupPath));

                // バックアップを接続してデータを取得
                using var connection = new SqliteConnection(
                    $"Data Source={backupPath}");

                connection.Open();

                using var command = connection.CreateCommand();
                command.CommandText = "SELECT Title FROM Todos;";

                // 保存されたデータを確認
                Assert.Equal("C#の勉強", command.ExecuteScalar());
            }
            finally
            {
                // SQLiteの接続プールをクリア
                SqliteConnection.ClearAllPools();

                // バックアップファイルを削除
                File.Delete(backupPath);
            }
        }

        // 短時間に複数回バックアップしても別々のファイルが作成される
        [Fact]
        public void BackupDatabase_ShouldCreateUniqueFileNames()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            string firstBackupPath = repository.BackupDatabase();
            string secondBackupPath = repository.BackupDatabase();

            try
            {
                // ファイル名が異なることを確認
                Assert.NotEqual(firstBackupPath, secondBackupPath);

                // 両方のファイルが存在することを確認
                Assert.True(File.Exists(firstBackupPath));
                Assert.True(File.Exists(secondBackupPath));
            }
            finally
            {
                SqliteConnection.ClearAllPools();

                File.Delete(firstBackupPath);
                File.Delete(secondBackupPath);
            }
        }

        // バックアップからデータを復元できることを確認する
        [Fact]
        public void RestoreDatabase_ShouldRestoreBackupData()
        {
            // テスト用フォルダーを作成
            string testDirectory = Path.Combine(
                Path.GetTempPath(), Guid.NewGuid().ToString());

            string databasePath = Path.Combine(testDirectory, "test.db");
            string sourcePath = Path.Combine(testDirectory, "Source", "source.db");
            string? backupPath = null;

            var repository = new TodoRepository(databasePath);
            var sourceRepository = new TodoRepository(sourcePath);

            try
            {
                // データベースを初期化
                repository.InitializeDatabase();
                sourceRepository.InitializeDatabase();

                // 復元前のデータを登録
                repository.InsertTodo("古いタスク");

                sourceRepository.InsertTodo("新しいタスク");

                // バックアップを作成して復元
                backupPath = sourceRepository.BackupDatabase();
                repository.RestoreDatabase(backupPath);

                // 復元結果を確認
                var todos = repository.GetAllTodos();

                Assert.Single(todos);

                Assert.Equal("新しいタスク", todos[0].Title);
            }
            finally
            {
                // SQLiteの接続プールを解放
                SqliteConnection.ClearAllPools();

                // バックアップファイルを削除
                if (backupPath != null && File.Exists(backupPath))
                    File.Delete(backupPath);

                // テスト用フォルダーを削除
                try
                {
                    Directory.Delete(testDirectory, true);
                }
                catch (IOException)
                {
                }
            }
        }

        // 空のバックアップファイルパスは指定できないことを確認する
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\t")]
        public void RestoreDatabase_ShouldThrowArgumentException_WhenBackupPathIsEmpty(
            string? backupPath)
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 復元前のタスクを登録
            repository.InsertTodo("残すべきタスク");

            // 空のパスを指定すると例外が発生する
            Assert.Throws<ArgumentException>(() =>
                repository.RestoreDatabase(backupPath!));

            // 元のタスクが残っていることを確認
            var todos = repository.GetAllTodos();

            Assert.Single(todos);
            Assert.Equal("残すべきタスク", todos[0].Title);
        }

        // 存在しないバックアップファイルは復元できないことを確認する
        [Fact]
        public void RestoreDatabase_ShouldThrowFileNotFoundException_WhenBackupFileDoesNotExist()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 復元前のタスクを登録
            repository.InsertTodo("残すべきタスク");

            // 存在しないファイルのパスを作成
            string missingBackupPath = Path.Combine(
                Path.GetTempPath(), $"{Guid.NewGuid()}.db");

            // ファイルが存在しないことを確認
            Assert.False(File.Exists(missingBackupPath));

            // ファイルが存在しないため例外が発生することを確認
            Assert.Throws<FileNotFoundException>(() =>
                repository.RestoreDatabase(missingBackupPath));

            // 元のタスクが残っていることを確認
            var todos = repository.GetAllTodos();

            Assert.Single(todos);
            Assert.Equal("残すべきタスク", todos[0].Title);
        }

        // 必要なテーブルがないバックアップは復元できないことを確認する
        [Fact]
        public void RestoreDatabase_ShouldThrowException_WhenTodosTableDoesNotExist()
        {
            // テスト用フォルダーを作成
            string testDirectory = Path.Combine(
                Path.GetTempPath(), Guid.NewGuid().ToString());

            string databasePath = Path.Combine(testDirectory, "test.db");
            string invalidBackupPath = Path.Combine(testDirectory, "invalid.db");

            var repository = new TodoRepository(databasePath);

            try
            {
                // データベースを初期化してタスクを登録
                repository.InitializeDatabase();
                repository.InsertTodo("残すべきタスク");

                // Todosテーブルが存在しないSQLiteデータベースを作成
                using (var connection = new SqliteConnection(
                    $"Data Source={invalidBackupPath}"))
                {
                    connection.Open();
                }

                // 不正なバックアップの復元で例外が発生することを確認
                Assert.Throws<InvalidDataException>(() =>
                    repository.RestoreDatabase(invalidBackupPath));

                // 復元前のタスクが残っていることを確認
                var todos = repository.GetAllTodos();

                Assert.Single(todos);
                Assert.Equal("残すべきタスク", todos[0].Title);
            }
            finally
            {
                // SQLiteの接続プールを解放
                SqliteConnection.ClearAllPools();

                // テスト用フォルダーを削除
                try
                {
                    Directory.Delete(testDirectory, true);
                }
                catch (IOException)
                {
                }
            }
        }

        // 必要な列が不足しているバックアップは復元できないことを確認する
        [Fact]
        public void RestoreDatabase_ShouldThrowException_WhenRequiredColumnIsMissing()
        {
            string testDirectory = Path.Combine(
                Path.GetTempPath(), Guid.NewGuid().ToString());

            string databasePath = Path.Combine(testDirectory, "test.db");
            string invalidBackupPath = Path.Combine(testDirectory, "invalid.db");

            var repository = new TodoRepository(databasePath);

            try
            {
                repository.InitializeDatabase();
                repository.InsertTodo("残すべきタスク");

                // Priority列がないTodosテーブルを作成
                using (var connection = new SqliteConnection(
                    $"Data Source={invalidBackupPath}"))
                {
                    connection.Open();

                    using var command = connection.CreateCommand();

                    command.CommandText = @"
                        CREATE TABLE Todos (
                            Id INTEGER PRIMARY KEY,
                            Title TEXT,
                            IsCompleted INTEGER,
                            DueDate TEXT
                );
            ";

                    command.ExecuteNonQuery();
                }

                // 必要な列がないため例外が発生する
                Assert.Throws<InvalidDataException>(() =>
                    repository.RestoreDatabase(invalidBackupPath));

                // 元のタスクが残っていることを確認
                var todos = repository.GetAllTodos();

                Assert.Single(todos);
                Assert.Equal("残すべきタスク", todos[0].Title);
            }
            finally
            {
                SqliteConnection.ClearAllPools();

                try
                {
                    Directory.Delete(testDirectory, true);
                }
                catch (IOException)
                {
                }
            }
        }


        // 4つのテーブルに必要なカラムが不足している場合、バックアップを復元できないことを確認する
        [Theory]
        // Todos
        [InlineData("Todos", "Id")]
        [InlineData("Todos", "Title")]
        [InlineData("Todos", "IsCompleted")]
        [InlineData("Todos", "DueDate")]
        [InlineData("Todos", "DueTime")]
        [InlineData("Todos", "Priority")]
        [InlineData("Todos", "SortOrder")]
        [InlineData("Todos", "ParentId")]
        [InlineData("Todos", "ListId")]
        [InlineData("Todos", "IsFavorite")]

        // Tags
        [InlineData("Tags", "Id")]
        [InlineData("Tags", "Name")]
        [InlineData("Tags", "Color")]
        [InlineData("Tags", "SortOrder")]

        // TodoTags
        [InlineData("TodoTags", "TodoId")]
        [InlineData("TodoTags", "TagId")]

        // TodoLists
        [InlineData("TodoLists", "Id")]
        [InlineData("TodoLists", "Name")]
        [InlineData("TodoLists", "Emoji")]
        [InlineData("TodoLists", "SortOrder")]

        public void RestoreDatabase_ShouldThrowInvalidDataException_WhenAnyRequiredColumnIsMissing(
            string missingTable,
            string missingColumn)
        {
            string testDirectory = Path.Combine(
                Path.GetTempPath(),
                Guid.NewGuid().ToString());

            string databasePath = Path.Combine(
                testDirectory, "test.db");

            string invalidBackupPath = Path.Combine(
                testDirectory, "invalid.db");

            var repository = new TodoRepository(databasePath);

            try
            {
                repository.InitializeDatabase();

                // 復元前のタスクを登録
                repository.InsertTodo("残すべきタスク");

                // 各テーブルに必要なカラム
                var requiredColumns =
                    new Dictionary<string, string[]>
                    {
                        ["Todos"] = new[]
                        {
                            "Id", "Title", "IsCompleted",
                            "DueDate", "DueTime", "Priority",
                            "SortOrder", "ParentId", "ListId",
                            "IsFavorite"
                        },

                        ["Tags"] = new[]
                        {
                            "Id", "Name", "Color", "SortOrder"
                        },

                        ["TodoTags"] = new[]
                        {
                            "TodoId", "TagId"
                        },

                        ["TodoLists"] = new[]
                        {
                            "Id", "Name", "Emoji", "SortOrder"
                        }
                    };

                // 不足するカラムを除いたテーブルを作成
                using (var connection = new SqliteConnection(
                    $"Data Source={invalidBackupPath}"))
                {
                    connection.Open();

                    foreach (var table in requiredColumns)
                    {
                        string[] columns = table.Value
                            .Where(column =>
                                table.Key != missingTable ||
                                column != missingColumn)
                            .ToArray();

                        string columnDefinitions = string.Join(
                            ", ",
                            columns.Select(column =>
                                $"\"{column}\" TEXT"));

                        using var command =
                            connection.CreateCommand();

                        command.CommandText =
                            $"CREATE TABLE \"{table.Key}\" " +
                            $"({columnDefinitions});";

                        command.ExecuteNonQuery();
                    }
                }

                // 不足したカラムが検出されることを確認
                InvalidDataException exception =
                    Assert.Throws<InvalidDataException>(() =>
                        repository.RestoreDatabase(invalidBackupPath));

                Assert.Contains(missingTable, exception.Message);
                Assert.Contains(missingColumn, exception.Message);

                // 復元前のデータが残っていることを確認
                var todos = repository.GetAllTodos();

                Assert.Single(todos);
                Assert.Equal("残すべきタスク", todos[0].Title);
            }
            finally
            {
                SqliteConnection.ClearAllPools();

                try
                {
                    Directory.Delete(testDirectory, true);
                }
                catch (IOException)
                {
                }
            }
        }

        // 現在のデータベース自身を復元元に指定できないことを確認する
        [Fact]
        public void RestoreDatabase_ShouldThrowException_WhenUsingCurrentDatabase()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            repository.InsertTodo("残すべきタスク");

            // 現在のデータベース自身を復元元に指定
            Assert.Throws<ArgumentException>(() =>
                repository.RestoreDatabase(db.DatabasePath));

            // 元のタスクが残っていることを確認
            var todos = repository.GetAllTodos();

            Assert.Single(todos);
            Assert.Equal("残すべきタスク", todos[0].Title);
        }

        // SQLite形式ではないファイルは復元できないことを確認する
        [Fact]
        public void RestoreDatabase_ShouldThrowSqliteException_WhenFileIsNotSQLiteDatabase()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 復元前のタスクを登録
            repository.InsertTodo("残すべきタスク");

            string invalidBackupPath = Path.Combine(
                Path.GetTempPath(), $"{Guid.NewGuid()}.db");

            try
            {
                // SQLiteではない通常のテキストファイルを作成
                File.WriteAllText(
                    invalidBackupPath,
                    "これはSQLiteデータベースではありません。");

                // SQLiteとして読み込めないため例外が発生する
                Assert.Throws<SqliteException>(() =>
                    repository.RestoreDatabase(invalidBackupPath));

                // 元のタスクが残っていることを確認
                var todos = repository.GetAllTodos();

                Assert.Single(todos);
                Assert.Equal("残すべきタスク", todos[0].Title);
            }
            finally
            {
                SqliteConnection.ClearAllPools();

                if (File.Exists(invalidBackupPath))
                {
                    File.Delete(invalidBackupPath);
                }
            }
        }

        // データベースの保存先を取得できることを確認する
        [Fact]
        public void ShowSavePath_ShouldReturnDatabasePath()
        {
            using var db = new TestDatabase();

            // 保存先を取得
            string path = db.Repository.ShowSavePath();

            // 保存先が正しいことを確認
            Assert.Equal(db.DatabasePath, path);
        }

        // バックアップからすべてのデータを復元できること
        [Fact]
        public void RestoreDatabase_ShouldRestoreAllData_AndBackupCurrentDatabase()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 復元対象となるデータを登録
            int listId = repository.InsertTodoList("仕事", "💼");

            int tagId = repository.InsertTag(
                "重要",
                "#FF0000");

            DateTime dueDate = new DateTime(2026, 12, 20);
            TimeOnly dueTime = new TimeOnly(9, 30);

            int todoId = repository.InsertTodo(
                "バックアップ対象のタスク",
                dueDate,
                TodoPriority.High,
                listId: listId,
                dueTime: dueTime);

            repository.SetTodoTags(
                todoId,
                new[] { tagId });

            // バックアップを作成
            string backupPath = repository.BackupDatabase();

            // バックアップ作成後に別のデータを追加
            repository.InsertTodo("復元後に追加されたタスク");
            repository.InsertTag("復元後のタグ");
            repository.InsertTodoList("復元後のリスト");

            // バックアップから復元
            repository.RestoreDatabase(backupPath);

            // タスクがバックアップ時点の内容に戻っていること
            TodoItem restoredTodo = Assert.Single(
                repository.GetAllTodos());

            Assert.Equal(todoId, restoredTodo.Id);
            Assert.Equal("バックアップ対象のタスク", restoredTodo.Title);
            Assert.Equal(dueDate, restoredTodo.DueDate);
            Assert.Equal(dueTime, restoredTodo.DueTime);
            Assert.Equal(TodoPriority.High, restoredTodo.Priority);
            Assert.Equal(listId, restoredTodo.ListId);

            // タスクに登録されていたタグも復元されていること
            Tag restoredTag = Assert.Single(restoredTodo.Tags);

            Assert.Equal(tagId, restoredTag.Id);
            Assert.Equal("重要", restoredTag.Name);
            Assert.Equal("#FF0000", restoredTag.Color);

            // タグ一覧も復元されていること
            Tag tag = Assert.Single(repository.GetAllTags());

            Assert.Equal(tagId, tag.Id);
            Assert.Equal("重要", tag.Name);

            // リスト一覧も復元されていること
            TodoList restoredList = Assert.Single(
                repository.GetAllTodoLists());

            Assert.Equal(listId, restoredList.Id);
            Assert.Equal("仕事", restoredList.Name);
            Assert.Equal("💼", restoredList.Emoji);

            // 復元前のデータベースが安全用バックアップとして保存されていること
            string backupDirectory = Path.Combine(
                db.DirectoryPath,
                "Backups");

            string[] backupFiles = Directory.GetFiles(
                backupDirectory,
                "*.db");

            Assert.Equal(2, backupFiles.Length);

            bool safetyBackupExists = backupFiles.Any(path =>
            {
                var backupRepository = new TodoRepository(path);

                return backupRepository.GetAllTodos()
                    .Any(todo =>
                        todo.Title == "復元後に追加されたタスク");
            });

            Assert.True(safetyBackupExists);
        }

        // 不正なバックアップでは安全用バックアップを作成しないこと
        [Fact]
        public void RestoreDatabase_ShouldNotCreateSafetyBackup_WhenBackupSchemaIsInvalid()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 現在のデータを登録
            repository.InsertTodo("現在のタスク");

            // テーブルが存在しないSQLiteデータベースを作成
            string invalidBackupPath = Path.Combine(
                db.DirectoryPath,
                "invalid.db");

            using (var connection = new SqliteConnection(
                $"Data Source={invalidBackupPath}"))
            {
                connection.Open();
            }

            // 不正なバックアップなので例外が発生する
            Assert.Throws<InvalidDataException>(() =>
                repository.RestoreDatabase(invalidBackupPath));

            // 現在のデータが維持されていること
            TodoItem todo = Assert.Single(
                repository.GetAllTodos());

            Assert.Equal("現在のタスク", todo.Title);

            // 安全用バックアップフォルダが作成されていないこと
            string backupDirectory = Path.Combine(
                db.DirectoryPath,
                "Backups");

            Assert.False(Directory.Exists(backupDirectory));
        }

// タグ関連
        // タグの追加
        [Fact]
        public void InsertTag_ShouldSaveTag()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タグを登録
            int id = repository.InsertTag("勉強");

            // 登録したタグを取得
            var tag = Assert.Single(repository.GetAllTags());

            // 結果を確認
            Assert.Equal(id, tag.Id);
            Assert.Equal("勉強", tag.Name);
        }

        // 同じタグが重複して登録されないことを確認
        [Fact]
        public void InsertTag_ShouldReturnSameId_WhenTagAlreadyExists()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            int firstId = repository.InsertTag("勉強");
            int secondId = repository.InsertTag(" 勉強 ");

            Assert.Equal(firstId, secondId);
            Assert.Single(repository.GetAllTags());
        }

        // タスクとタグの紐づけを確認
        [Fact]
        public void SetTodoTags_ShouldSaveRelationships()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            int todoId = repository.InsertTodo("C#の勉強");

            // タグを登録
            int studyId = repository.InsertTag("勉強");
            int workId = repository.InsertTag("仕事");

            // タスクにタグを設定
            repository.SetTodoTags(
                todoId,
                new[] { studyId, workId, studyId });

            // タグを取得
            var tags = repository.GetTagsForTodo(todoId);

            // 結果を確認
            Assert.Equal(
                new[] { studyId, workId },
                tags.Select(tag => tag.Id));
        }

        // タスクとタグを一緒に取得できることを確認
        [Fact]
        public void GetAllTodos_ShouldLoadAssignedTags()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            int todoId = repository.InsertTodo("C#の勉強");

            // タグを登録
            int studyId = repository.InsertTag("勉強");
            int programmingId = repository.InsertTag("プログラミング");

            // タスクにタグを設定
            repository.SetTodoTags(
                todoId,
                new[] { studyId, programmingId });

            // タスクを取得
            TodoItem todo = Assert.Single(
                repository.GetAllTodos());

            // タグ情報を確認
            Assert.Equal(
                new[] { studyId, programmingId },
                todo.Tags.Select(tag => tag.Id));
        }

        // タグを削除してもタスク本体は残ることを確認
        [Fact]
        public void DeleteTag_ShouldKeepTodoAndRemoveRelationship()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクを登録
            int todoId = repository.InsertTodo("C#の勉強");

            // タグを登録
            int tagId = repository.InsertTag("勉強");

            // タスクにタグを設定
            repository.SetTodoTags(
                todoId,
                new[] { tagId });

            // タグを削除
            bool result = repository.DeleteTag(tagId);

            // タスクを再取得
            TodoItem todo = Assert.Single(
                repository.GetAllTodos());

            // 削除結果を確認
            Assert.True(result);

            // タスクは残っている
            Assert.Equal(todoId, todo.Id);

            // タグの紐づけは削除されている
            Assert.Empty(todo.Tags);

            // タグ自体も削除されている
            Assert.Empty(repository.GetAllTags());
        }

        // タグの色を保存できるか
        [Fact]
        public void UpdateTagColor_ShouldSaveColor()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タグを登録
            int tagId = repository.InsertTag("勉強");

            // 色を変更
            bool result = repository.UpdateTagColor(
                tagId,
                "#DCFCE7");

            // タグを再取得
            Tag tag = Assert.Single(repository.GetAllTags());

            // 結果を確認
            Assert.True(result);
            Assert.Equal("#DCFCE7", tag.Color);
        }

        // 不正な色を保存できないか
        [Theory]
        [InlineData("red")]
        [InlineData("#123")]
        [InlineData("123456")]
        [InlineData("#GGGGGG")]
        [InlineData("")]
        [InlineData(null)]
        public void UpdateTagColor_ShouldThrowException_WhenColorIsInvalid(string? color)
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            int tagId = repository.InsertTag("勉強");

            Assert.Throws<ArgumentException>(() =>
                repository.UpdateTagColor(tagId, color!));
        }

        // タスク取得時にも色を取得できるか
        [Fact]
        public void GetTagsForTodo_ShouldReturnTagColor()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // タスクとタグを登録
            int todoId = repository.InsertTodo("C#の勉強");
            int tagId = repository.InsertTag("勉強");

            // 色を変更
            repository.UpdateTagColor(tagId, "#F3E8FF");

            // 紐づける
            repository.SetTodoTags(
                todoId,
                new[] { tagId });

            // タグを取得
            Tag tag = Assert.Single(
                repository.GetTagsForTodo(todoId));

            Assert.Equal("勉強", tag.Name);
            Assert.Equal("#F3E8FF", tag.Color);
        }

        // タグ名が変更されること
        [Fact]
        public void UpdateTagName_ShouldUpdateName()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            int tagId = repository.InsertTag("勉強");

            bool result = repository.UpdateTagName(
                tagId,
                "学習");

            Tag tag = Assert.Single(repository.GetAllTags());

            Assert.True(result);
            Assert.Equal("学習", tag.Name);
        }

        // タグの紐づけが維持されること
        [Fact]
        public void UpdateTagName_ShouldKeepTodoRelationship()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            int todoId = repository.InsertTodo("C#の勉強");
            int tagId = repository.InsertTag("勉強");

            repository.SetTodoTags(todoId, new[] { tagId });

            repository.UpdateTagName(tagId, "学習");

            TodoItem todo = Assert.Single(
                repository.GetAllTodos());

            Tag tag = Assert.Single(todo.Tags);

            Assert.Equal(tagId, tag.Id);
            Assert.Equal("学習", tag.Name);
        }

        // 同じ名前への変更を拒否すること
        [Fact]
        public void UpdateTagName_ShouldThrowException_WhenNameAlreadyExists()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            int firstId = repository.InsertTag("勉強");
            repository.InsertTag("仕事");

            Assert.Throws<InvalidOperationException>(() =>
                repository.UpdateTagName(firstId, "仕事"));
        }

        // 空欄への変更を拒否すること
        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public void UpdateTagName_ShouldThrowException_WhenNameIsInvalid(
            string? name)
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            int tagId = repository.InsertTag("勉強");

            Assert.Throws<ArgumentException>(() =>
                repository.UpdateTagName(tagId, name!));
        }


        // 時刻の保存・更新・検索ができることを確認する
        [Fact]
        public void DueTime_ShouldBeSavedUpdatedAndReturnedBySearch()
        {
            using var db = new TestDatabase();
            var repository = db.Repository;

            // 時刻付きのタスクを追加
            DateTime dueDate = new DateTime(2026, 12, 10);
            TimeOnly dueTime = new TimeOnly(9, 30);

            int id = repository.InsertTodo(
                "時刻付きタスク",
                dueDate,
                TodoPriority.High,
                dueTime: dueTime);

            // 保存されたタスクを取得
            var addedTodo = repository.GetAllTodos()
                .Single(todo => todo.Id == id);

            // 保存結果を確認
            Assert.Equal(dueTime, addedTodo.DueTime);
            Assert.Equal(dueDate, addedTodo.DueDate);

            // 時刻を変更
            TimeOnly updatedDueTime = new TimeOnly(14, 15);

            bool updated = repository.UpdateTodoDetails(
                id,
                "更新したタスク",
                new DateTime(2026, 12, 11),
                TodoPriority.Medium,
                updatedDueTime);

            Assert.True(updated);

            // 検索して時刻を確認
            var searchedTodo = Assert.Single(
                repository.SearchTodos("更新したタスク"));

            Assert.Equal(updatedDueTime, searchedTodo.DueTime);
            Assert.Equal(
                new DateTime(2026, 12, 11),
                searchedTodo.DueDate);
        }


        // テスト用データベース
        private sealed class TestDatabase : IDisposable
        {
            // テストごとに専用フォルダを作成
            public string DirectoryPath { get; } =
                Path.Combine(
                    Path.GetTempPath(),
                    $"MyTodoApp_Test_{Guid.NewGuid():N}");

            // テスト用データベースの保存先
            public string DatabasePath =>
                Path.Combine(DirectoryPath, "todos.db");

            // テストで使用するRepository
            public TodoRepository Repository { get; }

            // データベースを作成・初期化
            public TestDatabase()
            {
                Directory.CreateDirectory(DirectoryPath);

                Repository = new TodoRepository(DatabasePath);

                Repository.InitializeDatabase();
            }

            // テスト終了後にフォルダごと削除
            public void Dispose()
            {
                try
                {
                    if (Directory.Exists(DirectoryPath))
                    {
                        Directory.Delete(
                            DirectoryPath,
                            recursive: true);
                    }
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }
}