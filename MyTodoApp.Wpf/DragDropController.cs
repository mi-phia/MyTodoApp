
using MyTodoApp;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MyTodoApp.Wpf
{
    // ドラッグ＆ドロップ処理を管理するクラス
    internal sealed class DragDropController
    {
        private readonly ListBox _taskListBox;

        private readonly ListBox _tagListBox;

        private readonly ListBox _todoListListBox;

        private readonly TodoListViewModel _viewModel;

        private readonly TodoRepository _repository;



        // タスクのドラッグ開始位置
        private Point _taskDragStartPoint;

        // ドラッグ対象のタスク
        private TodoItem? _taskDragCandidate;

        // ドラッグが開始されたか
        private bool _taskDragStarted;

        // ドロップ先として強調表示しているタスク
        private ListBoxItem? _taskDropTargetItem;

        // 強調表示するタスクの枠
        private Border? _taskDropTargetBorder;


        // タグのドラッグ開始位置
        private Point _tagDragStartPoint;

        // ドラッグ対象のタグ
        private Tag? _tagDragCandidate;

        // ドラッグ対象のListBoxItem
        private ListBoxItem? _tagDragCandidateItem;

        // ドラッグが開始されたか
        private bool _tagDragStarted;

        // マウスを押したとき、タグが選択済みだったか
        private bool _tagWasSelectedOnMouseDown;


        // リストのドラッグ開始位置
        private Point _listDragStartPoint;

        // ドラッグ対象のリスト
        private TodoList? _listDragCandidate;

        // ドラッグ対象のListBoxItem
        private ListBoxItem? _listDragCandidateItem;

        // ドラッグが開始されたか
        private bool _listDragStarted;

        // マウスを押したとき、リストが選択済みだったか
        private bool _listWasSelectedOnMouseDown;


        // コンストラクター
        public DragDropController(
            ListBox taskListBox,
            ListBox tagListBox,
            ListBox todoListListBox,
            TodoListViewModel viewModel,
            TodoRepository repository)
        {
            _taskListBox = taskListBox;
            _tagListBox = tagListBox;
            _todoListListBox = todoListListBox;
            _viewModel = viewModel;
            _repository = repository;


            // タスク一覧のイベントを登録
            _taskListBox.PreviewMouseLeftButtonDown +=
                TaskListBox_PreviewMouseLeftButtonDown;

            _taskListBox.PreviewMouseMove +=
                TaskListBox_PreviewMouseMove;

            _taskListBox.PreviewMouseLeftButtonUp +=
                TaskListBox_PreviewMouseLeftButtonUp;

            _taskListBox.DragOver +=
                TaskListBox_DragOver;

            _taskListBox.Drop +=
                TaskListBox_Drop;


            // タグ一覧のドラッグ関連イベントを登録
            _tagListBox.PreviewMouseLeftButtonDown +=
                TagListBox_PreviewMouseLeftButtonDown;

            _tagListBox.PreviewMouseMove +=
                TagListBox_PreviewMouseMove;

            _tagListBox.PreviewMouseLeftButtonUp +=
                TagListBox_PreviewMouseLeftButtonUp;

            _tagListBox.DragOver +=
                TagListBox_DragOver;

            _tagListBox.Drop +=
                TagListBox_Drop;


            // リスト一覧のドラッグ関連イベントを登録
            _todoListListBox.PreviewMouseLeftButtonDown +=
                TodoListListBox_PreviewMouseLeftButtonDown;

            _todoListListBox.PreviewMouseMove +=
                TodoListListBox_PreviewMouseMove;

            _todoListListBox.PreviewMouseLeftButtonUp +=
                TodoListListBox_PreviewMouseLeftButtonUp;

            _todoListListBox.DragOver +=
                TodoListListBox_DragOver;

            _todoListListBox.Drop +=
                TodoListListBox_Drop;
        }


    // タスク用
        // タスクのドラッグが始まったとき
        private void TaskListBox_PreviewMouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            ResetTaskDragState();

            // 手動並び替えが可能な状態か確認
            if (!CanManuallyReorderTasks())
            {
                return;
            }

            // 6つの点の上で押されたか確認
            DependencyObject? source =
                e.OriginalSource as DependencyObject;

            if (!IsTaskDragHandle(source))
            {
                return;
            }

            // 押されたタスクを取得
            ListBoxItem? item =
                ItemsControl.ContainerFromElement(
                    _taskListBox,
                    source) as ListBoxItem;

            if (item?.DataContext is not TodoItem todo)
            {
                return;
            }

            // ドラッグ対象と開始位置を記録
            _taskDragCandidate = todo;
            _taskDragStartPoint = e.GetPosition(_taskListBox);
        }

        // マウスが動いたとき
        private void TaskListBox_PreviewMouseMove(
            object sender,
            MouseEventArgs e)
        {
            // 対象がない、またはドラッグ中なら何もしない
            if (_taskDragCandidate == null ||
                _taskDragStarted ||
                e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            // 現在のマウス位置
            Point currentPosition = e.GetPosition(_taskListBox);

            // 一定以上動いたか確認
            if (Math.Abs(currentPosition.X - _taskDragStartPoint.X)
                    < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(currentPosition.Y - _taskDragStartPoint.Y)
                    < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            // ドラッグ開始
            _taskDragStarted = true;

            // ドラッグ対象の表示部品を取得
            ListBoxItem? draggedItem =
                _taskListBox.ItemContainerGenerator.ContainerFromItem(
                    _taskDragCandidate) as ListBoxItem;

            // ドラッグ中は少し透明にする
            if (draggedItem != null)
            {
                draggedItem.Opacity = 0.45;
            }

            try
            {
                DragDrop.DoDragDrop(
                    _taskListBox,
                    _taskDragCandidate,
                    DragDropEffects.Move);
            }
            finally
            {
                // ドラッグ終了後は元の表示に戻す
                if (draggedItem != null)
                {
                    draggedItem.ClearValue(UIElement.OpacityProperty);
                }

                ResetTaskDragState();
            }
        }

        // マウスボタンを離したとき
        private void TaskListBox_PreviewMouseLeftButtonUp(
            object sender,
            MouseButtonEventArgs e)
        {
            ResetTaskDragState();
        }

        // ドラッグ用アイコンの上で押されたか確認
        private bool IsTaskDragHandle(DependencyObject? element)
        {
            while (element != null && element != _taskListBox)
            {
                if (element is FrameworkElement frameworkElement &&
                    frameworkElement.Name == "TaskDragHandle")
                {
                    return true;
                }

                element = VisualTreeHelper.GetParent(element);
            }

            return false;
        }

        // ドラッグ情報をリセット
        private void ResetTaskDragState()
        {
            ClearTaskDropTargetHighlight();

            _taskDragCandidate = null;
            _taskDragStarted = false;
            _taskDragStartPoint = new Point();
        }

        // 手動並び替えが可能な状態か確認
        private bool CanManuallyReorderTasks()
        {
            return
                _viewModel.SortMode == 3 &&
                string.IsNullOrWhiteSpace(_viewModel.SearchText) &&
                _viewModel.FilterMode == 0 &&
                _viewModel.SelectedTagId == 0 &&
                !_viewModel.ShowFavoritesOnly;
        }

        // ドロップ先のタスクを取得
        private TodoItem? GetTaskDropTarget(DragEventArgs e)
        {
            DependencyObject? source =
                e.OriginalSource as DependencyObject;

            ListBoxItem? item =
                ItemsControl.ContainerFromElement(
                    _taskListBox,
                    source) as ListBoxItem;

            return item?.DataContext as TodoItem;
        }

        // ドラッグ中の処理
        private void TaskListBox_DragOver(
            object sender,
            DragEventArgs e)
        {
            if (!CanManuallyReorderTasks() ||
                !e.Data.GetDataPresent(typeof(TodoItem)))
            {
                ClearTaskDropTargetHighlight();

                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }

            TodoItem? draggedTodo =
                e.Data.GetData(typeof(TodoItem)) as TodoItem;

            TodoItem? targetTodo =
                GetTaskDropTarget(e);

            if (draggedTodo == null)
            {
                ClearTaskDropTargetHighlight();
                e.Effects = DragDropEffects.None;
            }
            else if (targetTodo == null)
            {
                ClearTaskDropTargetHighlight();
                e.Effects = DragDropEffects.Move;
            }
            else if (
                draggedTodo.Id == targetTodo.Id ||
                draggedTodo.ListId != targetTodo.ListId ||
                draggedTodo.ParentId != targetTodo.ParentId)
            {
                ClearTaskDropTargetHighlight();
                e.Effects = DragDropEffects.None;
            }
            else
            {
                ListBoxItem? targetItem =
                    ItemsControl.ContainerFromElement(
                        _taskListBox,
                        e.OriginalSource as DependencyObject)
                    as ListBoxItem;

                SetTaskDropTargetHighlight(targetItem);

                e.Effects = DragDropEffects.Move;
            }

            e.Handled = true;
        }

        // ドロップしたときの処理
        private void TaskListBox_Drop(
            object sender,
            DragEventArgs e)
        {
            if (!CanManuallyReorderTasks())
            {
                return;
            }

            // 移動するタスク
            TodoItem? draggedTodo =
                e.Data.GetData(typeof(TodoItem)) as TodoItem;

            // ドロップ先のタスク
            TodoItem? targetTodo =
                GetTaskDropTarget(e);

            if (draggedTodo == null)
            {
                return;
            }

            // 同じグループか確認
            if (targetTodo != null &&
                (draggedTodo.Id == targetTodo.Id ||
                 draggedTodo.ListId != targetTodo.ListId ||
                 draggedTodo.ParentId != targetTodo.ParentId))
            {
                return;
            }

            // 同じ親・同じリストのタスクだけ取得
            List<TodoItem> siblings = _viewModel.Todos
                .Where(todo =>
                    todo.ListId == draggedTodo.ListId &&
                    todo.ParentId == draggedTodo.ParentId)
                .OrderBy(todo => todo.SortOrder)
                .ThenBy(todo => todo.Id)
                .ToList();

            // 移動前の位置
            int oldIndex = siblings.FindIndex(
                todo => todo.Id == draggedTodo.Id);

            if (oldIndex < 0)
            {
                return;
            }

            int newIndex;

            // 空白部分にドロップした場合は末尾
            if (targetTodo == null)
            {
                newIndex = siblings.Count - 1;
            }
            else
            {
                int targetIndex = siblings.FindIndex(
                    todo => todo.Id == targetTodo.Id);

                if (targetIndex < 0)
                {
                    return;
                }

                ListBoxItem? targetItem =
                    ItemsControl.ContainerFromElement(
                        _taskListBox,
                        e.OriginalSource as DependencyObject)
                    as ListBoxItem;

                if (targetItem == null)
                {
                    return;
                }

                Point position = e.GetPosition(targetItem);

                // 上半分なら前、下半分なら後ろ
                newIndex = targetIndex;

                if (position.Y >= targetItem.ActualHeight / 2)
                {
                    newIndex++;
                }

                // 元の位置を取り除く影響を補正
                if (oldIndex < newIndex)
                {
                    newIndex--;
                }
            }

            if (oldIndex == newIndex)
            {
                return;
            }

            // 並び替え
            siblings.RemoveAt(oldIndex);

            newIndex = Math.Clamp(
                newIndex,
                0,
                siblings.Count);

            siblings.Insert(
                newIndex,
                draggedTodo);

            // データベースに保存
            try
            {
                _repository.UpdateTodoSortOrders(siblings);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"並び替えの保存に失敗しました。\n{ex.Message}",
                    "保存エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return;
            }

            // 画面上の並び順を更新
            for (int i = 0; i < siblings.Count; i++)
            {
                siblings[i].SortOrder = i;
            }

            // 一覧を再表示
            _viewModel.TodosView.Refresh();

            e.Handled = true;
        }

        // ドロップ先のタスクを強調表示
        private void SetTaskDropTargetHighlight(ListBoxItem? item)
        {
            if (_taskDropTargetItem == item)
            {
                return;
            }

            ClearTaskDropTargetHighlight();

            if (item == null)
            {
                return;
            }

            Border? border = FindTaskItemBorder(item);

            if (border == null)
            {
                return;
            }

            _taskDropTargetItem = item;
            _taskDropTargetBorder = border;

            border.Background =
                new SolidColorBrush(Color.FromRgb(219, 234, 254));

            border.BorderBrush =
                new SolidColorBrush(Color.FromRgb(37, 99, 235));

            border.BorderThickness = new Thickness(2);
        }

        // タスクの外側のBorderを探す
        private Border? FindTaskItemBorder(DependencyObject parent)
        {
            if (parent is Border border &&
                border.Name == "TaskItemBorder")
            {
                return border;
            }

            for (int i = 0;
                 i < VisualTreeHelper.GetChildrenCount(parent);
                 i++)
            {
                DependencyObject child =
                    VisualTreeHelper.GetChild(parent, i);

                Border? result = FindTaskItemBorder(child);

                if (result != null)
                {
                    return result;
                }
            }

            return null;
        }

        // ドロップ先の強調表示を解除
        private void ClearTaskDropTargetHighlight()
        {
            if (_taskDropTargetBorder != null)
            {
                _taskDropTargetBorder.ClearValue(
                    Border.BackgroundProperty);

                _taskDropTargetBorder.ClearValue(
                    Border.BorderBrushProperty);

                _taskDropTargetBorder.ClearValue(
                    Border.BorderThicknessProperty);

                _taskDropTargetBorder = null;
            }

            _taskDropTargetItem = null;
        }


    // タグ用
        // タグ管理画面のタグが押されたとき
        private void TagListBox_PreviewMouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            // ドラッグ情報を初期化
            ResetTagDragState();

            // クリックされた場所から親要素をたどる
            DependencyObject? current =
                e.OriginalSource as DependencyObject;

            while (current != null && current != _tagListBox)
            {
                // ボタンが押された場合は対象外
                if (current is Button)
                {
                    return;
                }

                // タグの一覧項目を取得
                if (current is ListBoxItem item)
                {
                    if (item.DataContext is Tag tag)
                    {
                        // ドラッグ対象を保存
                        _tagDragCandidate = tag;

                        _tagDragCandidateItem = item;

                        // マウスを押した位置を保存
                        _tagDragStartPoint = e.GetPosition(_tagListBox);

                        // 押した時点で選択されていたか保存
                        _tagWasSelectedOnMouseDown = item.IsSelected;
                    }

                    return;
                }

                // 親要素へ移動
                current = VisualTreeHelper.GetParent(current);
            }
        }

        // タグ管理画面でマウスを移動したとき
        private void TagListBox_PreviewMouseMove(
            object sender,
            MouseEventArgs e)
        {
            // ドラッグ対象がない場合は何もしない
            if (_tagDragCandidate == null)
            {
                return;
            }

            // 左ボタンが押されていない場合は何もしない
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            // すでにドラッグが始まっている場合は何もしない
            if (_tagDragStarted)
            {
                return;
            }

            // 現在のマウス位置
            Point currentPosition = e.GetPosition(_tagListBox);

            // マウスの移動距離を確認
            double horizontalMove = Math.Abs(
                currentPosition.X - _tagDragStartPoint.X);

            double verticalMove = Math.Abs(
                currentPosition.Y - _tagDragStartPoint.Y);

            // 一定距離を移動するまではドラッグしない
            if (horizontalMove < SystemParameters.MinimumHorizontalDragDistance &&
                verticalMove < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            // ドラッグ開始
            _tagDragStarted = true;

            // タグをドラッグデータとして渡す
            DragDrop.DoDragDrop(
                _tagListBox,
                _tagDragCandidate,
                DragDropEffects.Move);
        }

        // タグ管理画面でマウスを離したとき
        private void TagListBox_PreviewMouseLeftButtonUp(
            object sender,
            MouseButtonEventArgs e)
        {
            // ドラッグ後なら絞り込み解除を行わない
            if (_tagDragStarted)
            {
                ResetTagDragState();
                return;
            }

            // 選択済みタグをクリックした場合
            if (_tagWasSelectedOnMouseDown &&
                _tagDragCandidateItem != null)
            {
                // マウスを離した場所の項目を取得
                ListBoxItem? releasedItem =
                    GetTagListBoxItem(
                        e.OriginalSource as DependencyObject);

                // 同じタグ上でマウスを離した場合だけ解除
                if (releasedItem == _tagDragCandidateItem)
                {
                    e.Handled = true;

                    releasedItem.IsSelected = false;

                    _tagListBox.SelectedItem = null;

                    // タグの絞り込みを解除
                    _viewModel.SelectedTagId = 0;
                }
            }

            // ドラッグ情報を初期化
            ResetTagDragState();
        }

        // マウス位置からListBoxItemを取得
        private ListBoxItem? GetTagListBoxItem(
            DependencyObject? current)
        {
            while (current != null && current != _tagListBox)
            {
                if (current is ListBoxItem item)
                {
                    return item;
                }

                current = VisualTreeHelper.GetParent(current);
            }

            return null;
        }

        // タグのドラッグ情報を初期状態に戻す
        private void ResetTagDragState()
        {
            _tagDragCandidate = null;

            _tagDragCandidateItem = null;

            _tagDragStarted = false;

            _tagWasSelectedOnMouseDown = false;
        }

        // タグをドラッグしているとき
        private void TagListBox_DragOver(
            object sender,
            DragEventArgs e)
        {
            // タグ以外のデータは受け付けない
            if (e.Data.GetDataPresent(typeof(Tag)))
            {
                e.Effects = DragDropEffects.Move;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        // タグをドロップしたとき
        private void TagListBox_Drop(
            object sender,
            DragEventArgs e)
        {
            // ドラッグされたタグを取得
            if (e.Data.GetData(typeof(Tag)) is not Tag draggedTag)
            {
                return;
            }

            // 現在のタグ一覧を取得
            List<Tag> currentTags =
                _viewModel.AvailableTags.ToList();

            // 移動元の位置を取得
            int oldIndex = currentTags.FindIndex(
                tag => tag.Id == draggedTag.Id);

            if (oldIndex < 0)
            {
                return;
            }

            // ドロップ先の項目を取得
            ListBoxItem? targetItem =
                GetTagListBoxItem(
                    e.OriginalSource as DependencyObject);

            int newIndex;

            // タグの上にドロップした場合
            if (targetItem?.DataContext is Tag targetTag)
            {
                int targetIndex = currentTags.FindIndex(
                    tag => tag.Id == targetTag.Id);

                // ドロップ先が見つからない場合
                if (targetIndex < 0)
                {
                    return;
                }

                // タグの中央より右側なら後ろに配置
                Point dropPosition = e.GetPosition(targetItem);

                bool insertAfter =
                    dropPosition.X >= targetItem.ActualWidth / 2;

                newIndex = targetIndex + (insertAfter ? 1 : 0);
            }
            else
            {
                // タグのない場所なら最後に配置
                newIndex = currentTags.Count;
            }

            // 移動元を取り除いた後の位置に調整
            if (oldIndex < newIndex)
            {
                newIndex--;
            }

            // 配列の範囲内に調整
            newIndex = Math.Clamp(
                newIndex,
                0,
                currentTags.Count - 1);

            // 同じ位置なら何もしない
            if (oldIndex == newIndex)
            {
                e.Handled = true;
                return;
            }

            // 新しい並び順を作成
            List<Tag> reorderedTags = currentTags.ToList();

            Tag movedTag = reorderedTags[oldIndex];

            reorderedTags.RemoveAt(oldIndex);

            reorderedTags.Insert(newIndex, movedTag);

            try
            {
                // データベースに保存
                _repository.UpdateTagSortOrders(reorderedTags);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"タグの並び替えに失敗しました。\n{ex.Message}",
                    "並び替えエラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                e.Handled = true;
                return;
            }

            // タグ管理画面の順番を変更
            _viewModel.AvailableTags.Move(
                oldIndex,
                newIndex);

            // 新しい順番をタグに反映
            for (int i = 0; i < _viewModel.AvailableTags.Count; i++)
            {
                _viewModel.AvailableTags[i].SortOrder = i;
            }

            // 絞り込み用タグ一覧も並び替える
            int oldFilterIndex =
                _viewModel.TagFilters.ToList().FindIndex(
                    tag => tag.Id == draggedTag.Id);

            if (oldFilterIndex >= 0)
            {
                _viewModel.TagFilters.Move(
                    oldFilterIndex,
                    newIndex + 1);
            }

            // タスクに登録済みのタグにも新しい順番を反映
            Dictionary<int, int> sortOrderByTagId =
                reorderedTags
                    .Select((tag, index) => new
                    {
                        tag.Id,
                        SortOrder = index
                    })
                    .ToDictionary(
                        item => item.Id,
                        item => item.SortOrder);

            foreach (TodoItem todo in _viewModel.Todos)
            {
                // タスク側のタグに新しい順番を設定
                foreach (Tag tag in todo.Tags)
                {
                    if (sortOrderByTagId.TryGetValue(
                        tag.Id,
                        out int sortOrder))
                    {
                        tag.SortOrder = sortOrder;
                    }
                }

                // タスク側のタグを並び替える
                List<Tag> orderedTags = todo.Tags
                    .OrderBy(tag => tag.SortOrder)
                    .ThenBy(tag => tag.Id)
                    .ToList();

                for (int i = 0; i < orderedTags.Count; i++)
                {
                    int currentIndex =
                        todo.Tags.IndexOf(orderedTags[i]);

                    if (currentIndex != i)
                    {
                        todo.Tags.Move(currentIndex, i);
                    }
                }
            }

            e.Handled = true;
        }


    // リスト用
        // リストが押されたとき
        private void TodoListListBox_PreviewMouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            // ドラッグ情報を初期化
            ResetTodoListDragState();

            // クリックされた項目を取得
            ListBoxItem? clickedItem =
                GetTodoListBoxItem(
                    e.OriginalSource as DependencyObject);

            // リストを取得
            if (clickedItem?.DataContext is TodoList todoList)
            {
                // ドラッグ対象を保存
                _listDragCandidate = todoList;

                _listDragCandidateItem = clickedItem;

                // マウスを押した位置を保存
                _listDragStartPoint = e.GetPosition(_todoListListBox);

                // 押した時点で選択されていたか保存
                _listWasSelectedOnMouseDown = clickedItem.IsSelected;
            }
        }

        // リスト上でマウスを移動したとき
        private void TodoListListBox_PreviewMouseMove(
            object sender,
            MouseEventArgs e)
        {
            // ドラッグ対象がない場合
            if (_listDragCandidate == null)
            {
                return;
            }

            // 左ボタンが押されていない場合
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            // すでにドラッグ中の場合
            if (_listDragStarted)
            {
                return;
            }

            // 現在のマウス位置
            Point currentPosition = e.GetPosition(_todoListListBox);

            // 移動距離
            double horizontalMove = Math.Abs(
                currentPosition.X - _listDragStartPoint.X);

            double verticalMove = Math.Abs(
                currentPosition.Y - _listDragStartPoint.Y);

            // 一定距離まではドラッグしない
            if (horizontalMove < SystemParameters.MinimumHorizontalDragDistance &&
                verticalMove < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            // ドラッグ開始
            _listDragStarted = true;

            // リストをドラッグデータとして渡す
            DragDrop.DoDragDrop(
                _todoListListBox,
                _listDragCandidate,
                DragDropEffects.Move);

            // ドラッグ情報を初期化
            ResetTodoListDragState();
        }

        // リスト上でマウスを離したとき
        private void TodoListListBox_PreviewMouseLeftButtonUp(
            object sender,
            MouseButtonEventArgs e)
        {
            // ドラッグ後なら選択解除を行わない
            if (_listDragStarted)
            {
                ResetTodoListDragState();
                return;
            }

            // 選択済みのリストをクリックした場合
            if (_listWasSelectedOnMouseDown &&
                _listDragCandidateItem != null)
            {
                // マウスを離した場所の項目を取得
                ListBoxItem? releasedItem =
                    GetTodoListBoxItem(
                        e.OriginalSource as DependencyObject);

                // 同じリスト上で離した場合だけ選択解除
                if (releasedItem == _listDragCandidateItem)
                {
                    e.Handled = true;

                    releasedItem.IsSelected = false;

                    _todoListListBox.SelectedItem = null;
                }
            }

            // ドラッグ情報を初期化
            ResetTodoListDragState();
        }

        // マウス位置からListBoxItemを取得
        private ListBoxItem? GetTodoListBoxItem(
            DependencyObject? current)
        {
            while (current != null && current != _todoListListBox)
            {
                if (current is ListBoxItem item)
                {
                    return item;
                }

                current = VisualTreeHelper.GetParent(current);
            }

            return null;
        }

        // リストのドラッグ情報を初期状態に戻す
        private void ResetTodoListDragState()
        {
            _listDragCandidate = null;

            _listDragCandidateItem = null;

            _listDragStarted = false;

            _listWasSelectedOnMouseDown = false;
        }

        // リストをドラッグしているとき
        private void TodoListListBox_DragOver(
            object sender,
            DragEventArgs e)
        {
            // リスト以外のデータは受け付けない
            if (e.Data.GetDataPresent(typeof(TodoList)))
            {
                e.Effects = DragDropEffects.Move;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        // リストをドロップしたとき
        private void TodoListListBox_Drop(
            object sender,
            DragEventArgs e)
        {
            // ドラッグされたリストを取得
            if (e.Data.GetData(typeof(TodoList))
                is not TodoList draggedList)
            {
                return;
            }

            // 現在のリスト一覧を取得
            List<TodoList> currentLists =
                _viewModel.TodoLists.ToList();

            // 移動元の位置
            int oldIndex = currentLists.FindIndex(
                list => list.Id == draggedList.Id);

            if (oldIndex < 0)
            {
                return;
            }

            // ドロップ先の項目を取得
            ListBoxItem? targetItem =
                GetTodoListBoxItem(
                    e.OriginalSource as DependencyObject);

            int newIndex;

            // リストの上にドロップした場合
            if (targetItem?.DataContext is TodoList targetList)
            {
                int targetIndex = currentLists.FindIndex(
                    list => list.Id == targetList.Id);

                if (targetIndex < 0)
                {
                    return;
                }

                // リストの中央より下側なら後ろに配置
                Point dropPosition = e.GetPosition(targetItem);

                bool insertAfter =
                    dropPosition.Y >= targetItem.ActualHeight / 2;

                newIndex = targetIndex + (insertAfter ? 1 : 0);
            }
            else
            {
                // リストのない場所なら最後に配置
                newIndex = currentLists.Count;
            }

            // 移動元を除いた位置に調整
            if (oldIndex < newIndex)
            {
                newIndex--;
            }

            // 範囲内に調整
            newIndex = Math.Clamp(
                newIndex,
                0,
                currentLists.Count - 1);

            // 同じ位置なら終了
            if (oldIndex == newIndex)
            {
                e.Handled = true;
                return;
            }

            // 新しい並び順を作成
            List<TodoList> reorderedLists =
                currentLists.ToList();

            TodoList movedList = reorderedLists[oldIndex];

            reorderedLists.RemoveAt(oldIndex);

            reorderedLists.Insert(newIndex, movedList);

            try
            {
                // データベースに保存
                _repository.UpdateTodoListSortOrders(
                    reorderedLists);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"リストの並び替えに失敗しました。\n{ex.Message}",
                    "並び替えエラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                e.Handled = true;
                return;
            }

            // リスト一覧の表示順を変更
            _viewModel.TodoLists.Move(
                oldIndex,
                newIndex);

            // 新しい順番を反映
            for (int i = 0; i < _viewModel.TodoLists.Count; i++)
            {
                _viewModel.TodoLists[i].SortOrder = i;
            }

            e.Handled = true;
        }
    }
}