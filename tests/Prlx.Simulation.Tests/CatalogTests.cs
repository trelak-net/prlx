// SPDX-License-Identifier: MIT
using Xunit;

namespace Prlx.Simulation.Tests;

public class CatalogTests
{
    [Fact]
    public void DirectoryPreservesEveryRowAndClassifiesPrimaryBodies()
    {
        var tree = new CatalogTree();
        Assert.Same(tree.Root, Assert.Single(tree.Rows("", BodyType.All)));
        Assert.Same(tree.Root, Assert.Single(tree.Rows("", BodyType.Star)));
        Assert.Equal(8, tree.Rows("", BodyType.Planet).Count());
        Assert.Equal(5, tree.Rows("", BodyType.Dwarf).Count());
        var earth = tree.Node("primary/earth");
        var moon = Assert.Single(earth.Children);
        Assert.Equal(BodyType.Moon, moon.Body!.Category);
        Assert.Same(earth, moon.Parent);
        Assert.Same(tree.Root, earth.Parent);
        Assert.Equal(new[] { "Phobos", "Deimos" }, tree.Node("primary/mars").Children.Select(n => n.Name));
        Assert.Same(moon, Assert.Single(tree.Rows("Ziemia", BodyType.Moon, b => b.Name == "Earth" ? "Ziemia" : b.Name)));
        Assert.Equal("Deimos", tree.Rows("Deimos", BodyType.All).First().Name);
        tree.Expand(tree.Root, true);
        Assert.DoesNotContain(moon, tree.Rows("", BodyType.All));
        foreach (var node in tree.Root.Children) tree.Expand(node, true);
        var all = tree.Rows("", BodyType.All).Where(x => x.Body != null).Select(x => x.Body!.Id);
        Assert.Equal(BodyCatalog.All.Select(x => x.Id).Order(), all.Order());
        tree.Expand(earth, false);
        Assert.DoesNotContain(moon, tree.Rows("", BodyType.All));
        Assert.Equal("Eris", tree.Rows("Dysnomia", BodyType.Binary).First().Parent!.Name);
    }
}
