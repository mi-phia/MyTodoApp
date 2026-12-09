using System;
using System.Collections.Generic;
using System.Text;

namespace MyTodoApp
{
    public class Tag

    {
        // タグID
        public int Id { get; set; }

        // タグ名
        public string Name { get; set; } = "";

        // タグの色（初期値は青）
        public string Color { get; set; } = "#87CEFA";

        // タグの表示順
        public int SortOrder { get; set; }
    }
}
