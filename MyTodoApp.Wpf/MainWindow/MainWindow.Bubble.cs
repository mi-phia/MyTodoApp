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
        // ふきだしに入力フォームを表示する
        private void ShowTaskInputPanel()
        {
            // 入力画面用の画像に変更
            SetBubbleIcon("ウナ仮2.png");

            // 入力フォームを表示
            TaskInputPanel.Visibility = Visibility.Visible;

            // セリフを非表示
            InputPanelGuidePanel.Visibility = Visibility.Collapsed;

            // 操作内容に応じて見出しを決定
            if (_editingTodo != null)
            {
                InputPanelHeaderTextBlock.Text =
                    $"「{_editingTodo.Title}」を編集しますか？";
            }
            else if (_subtaskParent != null)
            {
                InputPanelHeaderTextBlock.Text =
                    $"「{_subtaskParent.Title}」にタスクを追加しますか？";
            }
            else
            {
                InputPanelHeaderTextBlock.Text =
                    "タスクを追加しますか？";
            }

            // タスク名の入力欄にフォーカス
            TaskInputTextBox.Focus();
        }

        // 入力フォームを閉じてふきだしを表示する
        private void ShowInputPanelGuide(
            string header = "",
            string body = "",
            string imageFileName = "ウナ仮1.png")
        {
            // 入力フォームを非表示
            TaskInputPanel.Visibility = Visibility.Collapsed;

            // バックアップ用ボタンを非表示
            OpenBackupFolderButton.Visibility = Visibility.Collapsed;
            OpenBackupFolderButton.Tag = null;

            // 案内・報告を表示
            InputPanelGuidePanel.Visibility = Visibility.Visible;

            // 見出しと本文を設定
            InputPanelHeaderTextBlock.Text = header;
            InputPanelBodyTextBlock.Text = body;

            // 画像を切り替える
            SetBubbleIcon(imageFileName);
        }

        // 入力フォームを閉じずにふきだしを表示する
        private void ShowBubbleMessage(
            string header = "",
            string body = "何か手伝えることはございますか？",
            string imageFileName = "ウナ仮3.png")
        {
            // 入力フォームが開いている場合は変更しない
            if (TaskInputPanel.Visibility == Visibility.Visible)
            {
                return;
            }

            // バックアップ用ボタンを非表示
            OpenBackupFolderButton.Visibility = Visibility.Collapsed;
            OpenBackupFolderButton.Tag = null;

            // ふきだしの案内部分を表示
            InputPanelGuidePanel.Visibility = Visibility.Visible;

            // 見出しと本文を設定
            InputPanelHeaderTextBlock.Text = header;
            InputPanelBodyTextBlock.Text = body;

            // 操作結果の報告用画像に変更
            SetBubbleIcon(imageFileName);
        }

        // リストの表示が切り替わったとき
        private void ViewModel_PropertyChanged(
            object? sender,
            PropertyChangedEventArgs e)
        {
            // 選択リストの変更以外は無視
            if (e.PropertyName != nameof(TodoListViewModel.SelectedListId))
            {
                return;
            }

            // 削除確認画面が表示されている場合は優先する
            if (BubbleDeleteConfirmationPanel.Visibility
                == Visibility.Visible)
            {
                return;
            }

            // 吹き出しの説明が表示されている場合だけ更新する
            if (InputPanelGuidePanel.Visibility != Visibility.Visible)
            {
                return;
            }

            // カスタムリストを表示している場合
            if (_viewModel.SelectedListId.HasValue)
            {
                string listName = _viewModel.CurrentListName;

                ShowInputPanelGuide(
                    listName,
                    $"「{listName}」リストのタスクを表示しています。");
            }
            // 通常のタスク一覧を表示している場合
            else
            {
                ShowInputPanelGuide(
                    "タスク一覧",
                    "タスクを追加したり、編集したりできます。");
            }
        }

        // ふきだしの画像を切り替える
        private void SetBubbleIcon(string imageFileName)
        {
            // 画像の読み込み先を指定
            Uri imageUri = new Uri(
                $"pack://application:,,,/Assets/{imageFileName}",
                UriKind.Absolute);

            // 画像を設定
            BubbleIconRectangle.Fill = new ImageBrush
            {
                ImageSource = new BitmapImage(imageUri),
                Stretch = Stretch.UniformToFill
            };
        }

        // 画像アイコンがクリックされたとき
        private void BubbleIconButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 入力フォーム表示中は切り替えない
            if (TaskInputPanel.Visibility == Visibility.Visible)
            {
                return;
            }

            // 削除確認中は切り替えない
            if (BubbleDeleteConfirmationPanel.Visibility
                == Visibility.Visible)
            {
                return;
            }

            int nextIndex;

            // 直前と異なる番号をランダムに選ぶ
            do
            {
                nextIndex = Random.Shared.Next(0, 3);

            } while (nextIndex == _currentBubbleTestIndex);

            // 選択した番号を保存
            _currentBubbleTestIndex = nextIndex;

            // 選ばれた内容を表示
            switch (nextIndex)
            {
                case 0:
                    ShowInputPanelGuide(
                        "テスト①",
                        "これはテスト表示①です。");
                    break;

                case 1:
                    ShowInputPanelGuide(
                        "テスト②",
                        "これはテスト表示②です。");
                    break;

                case 2:
                    ShowInputPanelGuide(
                        "テスト③",
                        "これはテスト表示③です。");
                    break;
            }
        }
    }
}
