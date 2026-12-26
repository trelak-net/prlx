// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum BodyType { All, Star, Planet, Dwarf, Moon, Minor, Binary, Comet }

/// <summary>Missing minor-planet primaries are headings, never selectable flight destinations.</summary>
public sealed class CatalogNode(CatalogBody? body, string name, CatalogNode? parent)
{
    public CatalogBody? Body { get; } = body;
    public List<CatalogBody> Aliases { get; } = [];
    public string Name { get; } = name;
    public CatalogNode? Parent { get; } = parent;
    public int Depth => Parent == null ? 0 : Parent.Depth + 1;
    public List<CatalogNode> Children { get; } = [];
}

public sealed class CatalogTree
{
    private readonly HashSet<CatalogNode> _expanded = [];
    private readonly Dictionary<string, CatalogNode> _index = [];
    public CatalogNode Root { get; }
    public CatalogNode Node(string id) => _index[id];
    public bool Expanded(CatalogNode node) => _expanded.Contains(node);
    public void CollapseAll() => _expanded.Clear();
    public void Expand(CatalogNode node, bool expand)
    {
        if (expand && node.Children.Count > 0) _expanded.Add(node);
        else _expanded.Remove(node);
    }

    public CatalogTree()
    {
        var sun = BodyCatalog.Get("primary/sun");
        Root = _index[sun.Id] = new(sun, sun.Name, null);
        CatalogNode Add(CatalogNode parent, CatalogBody body)
        {
            var node = new CatalogNode(body, body.Name, parent);
            parent.Children.Add(node);
            return _index[body.Id] = node;
        }
        foreach (var id in new[] { "mercury", "venus", "earth", "mars", "jupiter", "saturn", "uranus", "neptune", "pluto" })
            Add(Root, BodyCatalog.Get("primary/" + id));
        Add(Node("primary/earth"), BodyCatalog.Get("primary/" + World.Moon));
        foreach (var body in BodyCatalog.All.Where(x => x.Kind == "sat"))
            Add(Node("primary/" + body.Group.ToLowerInvariant()), body);

        var primaries = new Dictionary<string, CatalogNode> { ["134340"] = Node("primary/pluto") };
        // The small-body tables also list Pluto and its moons. Use the planetary
        // records for navigation and keep both sets of identifiers searchable.
        void Alias(CatalogNode node, CatalogBody body)
        {
            node.Aliases.Add(body);
            _index.Add(body.Id, node);
        }
        foreach (var body in BodyCatalog.All.Where(x => x.Kind == "minor").OrderByDescending(x => x.Dwarf))
        {
            if (body.Designation == "134340") Alias(primaries["134340"], body);
            else primaries[body.Designation] = Add(Root, body);
        }
        foreach (var body in BodyCatalog.All.Where(x => x.Kind == "binary"))
        {
            string key = ParentKey(body);
            if (!primaries.TryGetValue(key, out var host))
            {
                host = primaries[key] = new(null, body.Group, Root);
                Root.Children.Add(host);
            }
            if (key == "134340" && host.Children.FirstOrDefault(x => x.Name == body.Name) is { } moon)
                Alias(moon, body);
            else Add(host, body);
        }
        foreach (var body in BodyCatalog.All.Where(x => x.Kind == "comet")) Add(Root, body);
    }

    internal static string ParentKey(CatalogBody body)
    {
        string host = body.Group;
        return host.StartsWith('(') ? host.Trim('(', ')') : host.Split(' ')[0];
    }

    public IEnumerable<CatalogNode> Rows(string query, BodyType type, Func<CatalogBody, string>? localName = null)
    {
        query = query.Trim();
        if (query.Length == 0 && type == BodyType.All) return Visible(Root);
        string Name(CatalogBody body) => body.Kind == "primary" && localName != null ? localName(body) : body.Name;
        bool Match(CatalogNode node) => node.Body is { } body && (type == BodyType.All || body.Category == type) &&
            (query == "" || body.Matches(query) || node.Aliases.Exists(a => a.Matches(query)) || Name(body).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                node.Parent?.Body is { Kind: "primary" } host && Name(host).Contains(query, StringComparison.OrdinalIgnoreCase));
        int Rank(CatalogBody body) => query == "" || Name(body).Equals(query, StringComparison.OrdinalIgnoreCase) ||
            body.Name.Equals(query, StringComparison.OrdinalIgnoreCase) || body.Designation.Equals(query, StringComparison.OrdinalIgnoreCase)
            ? 0 : Name(body).StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 1 : 2;
        return _index.Values.Where(Match).Distinct().OrderBy(n => Rank(n.Body!));
    }

    private IEnumerable<CatalogNode> Visible(CatalogNode node)
    {
        yield return node;
        if (!Expanded(node)) yield break;
        foreach (var child in node.Children)
            if (Expanded(child))
                foreach (var row in Visible(child)) yield return row;
            else yield return child;
    }
}
