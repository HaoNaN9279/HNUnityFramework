#nullable enable

using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.ControlRig;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Graph;

namespace HN.Framework.Core.Tests.Level.Logic.Graph
{
    [TestFixture]
    public class GraphSerializationTests
    {
        private static GraphData BuildSampleGraph()
        {
            var graph = new GraphData("g1", "Sample");

            var entry = new GraphNode("entry", "Entry", new GraphVector2(10f, 20f));
            entry.AddPort(new GraphPort("Out", GraphPortDirection.Output, "Flow"));
            entry.SetProperty("target", "idle");

            var idle = new GraphNode("idle", "State", new GraphVector2(100f, 20f));
            idle.AddPort(new GraphPort("In", GraphPortDirection.Input, "Flow"));
            idle.AddPort(new GraphPort("Out", GraphPortDirection.Output, "Flow"));
            idle.SetProperty("clip", "Idle");

            graph.AddNode(entry);
            graph.AddNode(idle);
            graph.AddEdge(new GraphEdge("entry", "Out", "idle", "In", "e1"));

            var group = new GraphGroup("grp", "Locomotion");
            group.AddNode("idle");
            group.Position = new GraphVector2(80f, 0f);
            group.Size = new GraphVector2(200f, 100f);
            graph.AddGroup(group);

            return graph;
        }

        private static GraphData Roundtrip(GraphData graph, string? typeName = null)
        {
            byte[] data = GraphDataSerializer.Serialize(graph);
            var restored = GraphDataSerializer.Deserialize(data, typeName);
            Assert.That(restored, Is.Not.Null);
            return restored!;
        }

        [Test]
        public void Roundtrip_PreservesGraphStructure()
        {
            var restored = Roundtrip(BuildSampleGraph());

            Assert.That(restored.Id, Is.EqualTo("g1"));
            Assert.That(restored.Name, Is.EqualTo("Sample"));
            Assert.That(restored.NodeCount, Is.EqualTo(2));
            Assert.That(restored.EdgeCount, Is.EqualTo(1));
            Assert.That(restored.GroupCount, Is.EqualTo(1));
        }

        [Test]
        public void Roundtrip_PreservesNodeFields()
        {
            var restored = Roundtrip(BuildSampleGraph());

            var idle = restored.GetNode("idle");
            Assert.That(idle, Is.Not.Null);
            Assert.That(idle!.Type, Is.EqualTo("State"));
            Assert.That(idle.Position, Is.EqualTo(new GraphVector2(100f, 20f)));
            Assert.That(idle.Ports.Count, Is.EqualTo(2));
            Assert.That(idle.HasPort("In", GraphPortDirection.Input), Is.True);
            Assert.That(idle.HasPort("Out", GraphPortDirection.Output), Is.True);
            Assert.That(idle.TryGetProperty("clip", out var clip), Is.True);
            Assert.That(clip, Is.EqualTo("Idle"));
        }

        [Test]
        public void Roundtrip_PreservesEdgeEndpoints()
        {
            var restored = Roundtrip(BuildSampleGraph());

            var edge = restored.GetEdge("e1");
            Assert.That(edge, Is.Not.Null);
            Assert.That(edge!.SourceNodeId, Is.EqualTo("entry"));
            Assert.That(edge.SourcePort, Is.EqualTo("Out"));
            Assert.That(edge.TargetNodeId, Is.EqualTo("idle"));
            Assert.That(edge.TargetPort, Is.EqualTo("In"));
        }

        [Test]
        public void Roundtrip_PreservesGroup()
        {
            var restored = Roundtrip(BuildSampleGraph());

            var group = restored.GetGroup("grp");
            Assert.That(group, Is.Not.Null);
            Assert.That(group!.Title, Is.EqualTo("Locomotion"));
            Assert.That(group.NodeIds, Is.EqualTo(new[] { "idle" }));
            Assert.That(group.Position, Is.EqualTo(new GraphVector2(80f, 0f)));
            Assert.That(group.Size, Is.EqualTo(new GraphVector2(200f, 100f)));
        }

        [Test]
        public void Roundtrip_RestoredGraphIsValid()
        {
            var restored = Roundtrip(BuildSampleGraph());

            Assert.That(restored.Validate(out var error), Is.True, error);
        }

        [Test]
        public void Roundtrip_EmptyGraph()
        {
            var restored = Roundtrip(new GraphData("empty", "Empty"));

            Assert.That(restored.Id, Is.EqualTo("empty"));
            Assert.That(restored.Nodes, Is.Empty);
            Assert.That(restored.Edges, Is.Empty);
            Assert.That(restored.Groups, Is.Empty);
        }

        [Test]
        public void Roundtrip_NodeWithNullTitle()
        {
            var graph = new GraphData("g1");
            graph.AddNode(new GraphNode("a", "State"));

            Assert.That(Roundtrip(graph).GetNode("a")!.Title, Is.Null);
        }

        [Test]
        public void Roundtrip_DerivedGraph_PreservesControls()
        {
            var graph = new ControlRigGraph("rig1", "Rig");
            graph.AddControl(new ControlRigControl
            {
                Name = "root",
                LocalPosition = new AnimationVector(1d, 2d, 3d),
                LocalRotation = AnimationQuaternion.AngleAxis(System.Math.PI / 2d, AnimationVector.Up),
            });
            graph.AddControl(new ControlRigControl
            {
                Name = "hand",
                ParentIndex = 0,
                Space = ControlSpace.Parent,
                BoneIndex = 4,
                LocalPosition = new AnimationVector(0d, 0.5d, 0d),
                Visible = false,
            });

            var restored = Roundtrip(graph, typeof(ControlRigGraph).AssemblyQualifiedName);

            Assert.That(restored, Is.TypeOf<ControlRigGraph>());
            var rig = (ControlRigGraph)restored;
            Assert.That(rig.Controls.Count, Is.EqualTo(2));
            Assert.That(rig.Controls[0].Name, Is.EqualTo("root"));
            Assert.That(rig.Controls[0].LocalPosition.Z, Is.EqualTo(3d).Within(1e-9));
            Assert.That(rig.Controls[0].LocalRotation.W, Is.EqualTo(System.Math.Cos(System.Math.PI / 4d)).Within(1e-6));
            Assert.That(rig.Controls[1].ParentIndex, Is.EqualTo(0));
            Assert.That(rig.Controls[1].Space, Is.EqualTo(ControlSpace.Parent));
            Assert.That(rig.Controls[1].BoneIndex, Is.EqualTo(4));
            Assert.That(rig.Controls[1].Visible, Is.False);
        }

        [Test]
        public void Deserialize_UnknownType_FallsBackToBaseGraph()
        {
            byte[] data = GraphDataSerializer.Serialize(BuildSampleGraph());

            var restored = GraphDataSerializer.Deserialize(data, "No.Such.Type, No.Such.Assembly");

            Assert.That(restored, Is.Not.Null);
            Assert.That(restored!.GetType(), Is.EqualTo(typeof(GraphData)));
            Assert.That(restored.NodeCount, Is.EqualTo(2));
        }

        [Test]
        public void Deserialize_CorruptPayload_ReturnsNull()
        {
            Assert.That(GraphDataSerializer.Deserialize(null), Is.Null);
            Assert.That(GraphDataSerializer.Deserialize(new byte[0]), Is.Null);
            Assert.That(GraphDataSerializer.Deserialize(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }), Is.Null);

            byte[] valid = GraphDataSerializer.Serialize(BuildSampleGraph());
            var truncated = new byte[8];
            System.Array.Copy(valid, truncated, truncated.Length);
            Assert.That(GraphDataSerializer.Deserialize(truncated), Is.Null);
        }

        [Test]
        public void Serialize_NullGraph_ReturnsEmptyArray()
        {
            Assert.That(GraphDataSerializer.Serialize(null), Is.Empty);
        }
    }
}
