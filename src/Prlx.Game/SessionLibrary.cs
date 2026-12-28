// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public partial class SessionScene
{
    internal IReadOnlyList<ReferenceEntry> Books => Encyclopedia.Entries(TranslationServer.GetLocale().StartsWith("pl", StringComparison.Ordinal) ? "pl" : "en");
    internal ReferenceEntry Book => Books[Choice];
    internal int LinkIndex { get => Top.LinkIndex; private set => Top.LinkIndex = value; }
    private int LinkCount => Book.Links.Length + (Book.CatalogId == null ? 0 : 1);

    internal void ReadBook(int index)
    {
        Choice = Math.Clamp(index, 0, Books.Count - 1);
        Top.BookId = Book.Id;
        LinkIndex = -1;
    }

    private void OpenLibrary()
    {
        string? body = SourceBody?.Id;
        Open(Screen.Library);
        ReadBook(body == null ? 0 : Books.ToList().FindIndex(b => b.CatalogId == body));
    }

    internal void Follow(int link)
    {
        if (link < Book.Links.Length)
            ReadBook(Books.ToList().FindIndex(b => b.Id == Book.Links[link]));
        else if (Book.CatalogId is { } id)
        {
            LinkIndex = -1;
            Catalog();
            var node = Tree.Node(id);
            for (var parent = node.Parent; parent != null; parent = parent.Parent) Tree.Expand(parent, true);
            Filter("");
            Highlight(Array.IndexOf(Results, node));
        }
    }

    private void LibraryAction(string id)
    {
        if (id == "ui.activate")
        {
            if (LinkIndex >= 0) Follow(LinkIndex);
            else if (LinkCount > 0) LinkIndex = 0;
            return;
        }
        if (LinkIndex >= 0 && id is "ui.next" or "ui.previous")
        {
            LinkIndex = (LinkIndex + LinkCount + (id == "ui.next" ? 1 : -1)) % LinkCount;
            return;
        }
        ReadBook(id switch
        {
            "ui.previous" => Choice - 1,
            "ui.next" => Choice + 1,
            "ui.first" => 0,
            "ui.last" => Books.Count - 1,
            "ui.page_up" => Choice - 10,
            "ui.page_down" => Choice + 10,
            _ => Choice
        });
    }
}
