// SPDX-License-Identifier: MIT
using Godot;

namespace Prlx.Game;

internal static partial class Models
{
    internal static Node3D Add(Node parent)
    {
        var node = new Node3D();
        parent.AddChild(node);
        return node;
    }

    private static void Ball(Node3D root, Vector3 position, Vector3 size, Material paint)
    {
        var part = new MeshInstance3D { Mesh = new SphereMesh { RadialSegments = 24, Rings = 12 }, Position = position, Scale = size, MaterialOverride = paint };
        root.AddChild(part);
    }

    internal static void Airlock(Node3D ship)
    {
        var hatch = Add(ship);
        hatch.Position = new(2.84f, 0, .4f);
        hatch.Rotation = new(0, Mathf.Pi / 2, 0);
        Tube(hatch, new(0, 0, -.52f), .68f, 1.08f, Steel);
        Ring(hatch, new(0, 0, .05f), .62f, .048f, Hull);
        Tube(hatch, new(0, 0, .055f), .51f, .05f, Dark, sides: 10);
        Ring(hatch, new(0, 0, .1f), .44f, .024f, Ice);
        Box(hatch, new(0, 0, .1f), new(.04f, .6f, .06f), Copper);
        Ring(ship, new(2.26f, 0, 3.54f), .41f, .017f, Amber);
    }

    internal sealed class Suit
    {
        public readonly Node3D Body;
        private readonly Node3D[] _legs = new Node3D[2], _arms = new Node3D[2];
        private readonly Node3D _jets;
        public Suit(Node parent)
        {
            Body = Add(parent);
            Ball(Body, new(0, .15f, 0), new(.57f, .78f, .42f), Hull);
            Box(Body, new(0, .12f, .25f), new(.48f, .65f, .24f), Steel);
            Box(Body, new(0, .12f, .39f), new(.39f, .39f, .08f), Hull);
            Box(Body, new(0, .22f, .44f), new(.24f, .05f, .012f), Ice);
            Box(Body, new(0, -.10f, 0), new(.55f, .08f, .48f), Dark);
            Box(Body, new(0, .21f, -.21f), new(.31f, .18f, .08f), Steel);
            Box(Body, new(0, .24f, -.26f), new(.18f, .04f, .02f), Ice);
            Ball(Body, new(0, .64f, 0), new(.49f, .52f, .51f), Hull);
            Ball(Body, new(0, .64f, -.104f), new(.46f, .36f, .42f), Paint("a46015", .74f));
            Ball(Body, new(0, .65f, -.14f), new(.43f, .31f, .4f), Glass);
            _jets = Add(Body);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                var leg = _legs[i] = Add(Body);
                leg.Position = new(.16f * side, -.13f, 0);
                Ball(leg, new(0, -.20f, 0), new(.27f, .49f, .29f), Hull);
                Ball(leg, new(0, -.51f, 0), new(.24f, .42f, .26f), Hull);
                Box(leg, new(0, -.39f, 0), new(.23f, .08f, .24f), Steel);
                Box(leg, new(0, -.69f, -.05f), new(.24f, .17f, .36f), Dark);
                var arm = _arms[i] = Add(Body);
                arm.Position = new(.31f * side, .36f, 0);
                Ball(arm, new(.024f * side, -.13f, 0), new(.22f, .36f, .24f), Hull);
                Box(arm, new(.025f * side, -.12f, 0), new(.22f, .066f, .22f), Copper);
                Ball(arm, new(.055f * side, -.365f, -.07f), new(.2f, .32f, .22f), Hull);
                Ball(arm, new(.055f * side, -.5f, -.15f), new(.18f, .2f, .2f), Dark);
                Tube(Body, new(.18f * side, -.08f, .42f), .058f, .12f, Carbon);
                Tube(_jets, new(.18f * side, -.08f, .57f), .045f, .21f, Ice, .006f);
            }
        }

        public void Animate(float stride, bool thrust = false)
        {
            _jets.Visible = thrust;
            for (int i = 0; i < 2; i++)
            {
                float angle = stride * (i == 0 ? 1 : -1);
                _legs[i].Rotation = new(angle * .42f, 0, 0);
                _arms[i].Rotation = new(.25f - angle * .36f, 0, 0);
            }
        }
    }
}
