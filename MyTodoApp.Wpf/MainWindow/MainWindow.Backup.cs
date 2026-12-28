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
    public partial class MainWindow
    {
        // 【バックアップ作成ボタン】がクリックされたときの処理
        private void BackupButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            try
            {

                // データベースのバックアップを作成
                string backupPath = _repository.BackupDatabase();

                // 操作結果を報告
                ShowBubbleMessage(
                    "バックアップを作成しました",
                    $"以下のファイルに、バックアップを作成しました。\n\n保存先：\n{backupPath}");

                // 保存フォルダーのパスを設定
                string backupDirectory =
                    Path.GetDirectoryName(backupPath)!;

                // ボタンに保存先を記憶
                OpenBackupFolderButton.Tag = backupDirectory;

                // 吹き出しが表示されている場合だけボタンを表示
                if (InputPanelGuidePanel.Visibility == Visibility.Visible)
                {
                    OpenBackupFolderButton.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                // 失敗した場合
                ShowBubbleMessage(
                    "バックアップに失敗しました…",
                    $"バックアップの作成に失敗しました。\n\n詳細：\n{ex.Message}");
            }
        }

        // 【バックアップ復元ボタン】がクリックされたときの処理
        private void RestoreButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // バックアップ保存フォルダを取得
            string databaseDirectory =
                System.IO.Path.GetDirectoryName(
                    _repository.ShowSavePath())!;

            string backupDirectory =
                System.IO.Path.Combine(
                    databaseDirectory,
                    "Backups");

            // ファイル選択画面を表示
            var dialog = new OpenFileDialog
            {
                Title = "復元するバックアップを選択",

                Filter =
                    "バックアップファイル (*.db)|*.db|すべてのファイル (*.*)|*.*",

                // バックアップフォルダを最初に表示
                InitialDirectory = Directory.Exists(backupDirectory)
                    ? backupDirectory
                    : databaseDirectory,

                // ファイル選択時の設定
                CheckFileExists = true,
                Multiselect = false
            };

            // ファイル選択画面を表示
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            // 復元前の確認
            MessageBoxResult result = MessageBox.Show(
                $"次のバックアップから復元します。\n\n" +
                $"{dialog.FileName}\n\n" +
                "現在のタスクは置き換えられます。\n" +
                "復元を実行してもよろしいですか？",

                "バックアップ復元の確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            // 「いいえ」の場合は終了
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                // データベースを復元
                _repository.RestoreDatabase(dialog.FileName);

                // テーブルが不足している場合は作成
                _repository.InitializeDatabase();

                // タスク一覧を再読み込み
                _manager.LoadTodosFromDatabase(_repository);

                // タグ一覧を再読み込み
                _viewModel.LoadTags(_repository);

                // リスト一覧を再読み込み
                _manager.LoadTodoListsFromDatabase(_repository);

                // 検索・絞り込みを初期状態に戻す
                _viewModel.SearchText = "";
                _viewModel.FilterMode = 0;
                _viewModel.SelectedTagId = 0;
                _viewModel.SelectedListId = null;

                // 一覧を更新
                _viewModel.TodosView.Refresh();

                // 入力フォームをリセット
                ResetInputForm();
                ResetInputMode();

                // ふきだしを元に戻す(?)
                ShowInputPanelGuide();

                // 操作結果を表示
                ShowBubbleMessage(
                    "バックアップを復元しました",
                    "指定されたバックアップデータを読み込みました");

                // 復元成功メッセージ
                MessageBox.Show(
                    "バックアップから復元しました。\n\n" +
                    "タスク一覧を更新しました。",
                    "復元完了",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                // 復元失敗メッセージ


                MessageBox.Show(
                    $"バックアップの復元に失敗しました。\n\n" +
                    $"詳細：\n{ex.Message}",
                    "復元エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // 【保存フォルダーを開くボタン】がクリックされたとき
        private void OpenBackupFolderButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 保存先のフォルダーを取得
            if (sender is not Button button ||
                button.Tag is not string folderPath ||
                !Directory.Exists(folderPath))
            {
                MessageBox.Show(
                    "保存先フォルダーが見つかりません。");

                return;
            }

            try
            {
                // エクスプローラーでフォルダーを開く
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = folderPath,
                        UseShellExecute = true
                    });
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"フォルダーを開けませんでした。\n\n詳細：\n{ex.Message}",
                    "フォルダーを開く際のエラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}
