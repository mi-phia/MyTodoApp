
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MyTodoApp
{
    public class TodoList : INotifyPropertyChanged
    {
        // リストID
        private int _id;

        // リスト名
        private string _name = "";

        // リストの絵文字
        private string _emoji = "";

        // リストの表示順
        public int SortOrder { get; set; }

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

        // リスト名
        public string Name
        {
            get => _name;
            set
            {
                if (_name == value) return;

                _name = value;
                OnPropertyChanged();
            }
        }

        // リストの絵文字
        public string Emoji
        {
            get => _emoji;
            set
            {
                if (_emoji == value) return;

                _emoji = value;
                OnPropertyChanged();
            }
        }


        // プロパティ変更通知イベント
        public event PropertyChangedEventHandler? PropertyChanged;

        // プロパティ変更通知
        private void OnPropertyChanged(
            [CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }
    }
}
