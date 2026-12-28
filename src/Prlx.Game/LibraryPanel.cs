// SPDX-License-Identifier: MIT
using Godot;

namespace Prlx.Game;

internal partial class SessionPanel
{
    private void Library()
    {
        Panel(40, 35, 1200, 650);
        Styled(74, 89, T("ENCYCLOPEDIA"), TextRole.PanelTitle, White);
        ButtonAt(1034, 60, 162, T("BACK"), () => Scene.Dispatch("ui.back"));
        var books = Scene.Books;
        int first = Scene.Choice / 10 * 10;
        Text(770, 87, $"{Scene.Choice + 1} / {books.Count}", 17, Aqua, true, 235, HorizontalAlignment.Right);
        ScrollBar(492, 132, 500, first, 10, books.Count);
        for (int i = first; i < Math.Min(first + 10, books.Count); i++)
        {
            int row = i;
            ButtonAt(72, 132 + (i - first) * 50, 408, books[i].Title, () => Scene.ReadBook(row), i == Scene.Choice, 45);
        }
        var book = Scene.Book;
        Text(526, 160, book.Title, 23, Aqua, true, 660);
        float y = 201;
        foreach (var paragraph in book.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string line = "";
            foreach (var word in paragraph.Split(' '))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (Width(next, Typography.Regular, 17) <= 654) { line = next; continue; }
                Text(526, y, line, 17, White);
                y += 23;
                line = word;
            }
            Text(526, y, line, 17, White);
            y += 33;
        }
        if (book.Links.Length > 0 || book.CatalogId != null)
            Text(526, 388, T("RELATED"), 16, Soft, true);
        for (int i = 0; i < book.Links.Length + (book.CatalogId == null ? 0 : 1); i++)
        {
            int link = i;
            string title = i == book.Links.Length ? T("CATALOG") + " →" : books.First(b => b.Id == book.Links[i]).Title;
            ButtonAt(526, 400 + i * 34, 660, title, () => Scene.Follow(link), Scene.LinkIndex == i, 31);
        }
    }
}
