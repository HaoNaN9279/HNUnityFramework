using HN.Framework.Core.Level.Logic.Animation.ControlRig;
using HN.Framework.Core.Level.Logic.Graph;
using HN.Framework.Editor.Graph;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Editor.Graph
{
    /// <summary>
    /// 图资产持久化测试（方案 B：不依赖 MemoryPack 源生成器）。
    /// </summary>
    [TestFixture]
    public class GraphAssetTests
    {
        private GraphAsset _asset;

        [SetUp]
        public void SetUp()
        {
            _asset = ScriptableObject.CreateInstance<GraphAsset>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_asset != null)
            {
                Object.DestroyImmediate(_asset);
            }
        }

        private static GraphData BuildGraph()
        {
            var graph = new GraphData("g1", "Sample");
            var node = new GraphNode("idle", "State", new GraphVector2(10f, 20f));
            node.AddPort(new GraphPort("In", GraphPortDirection.Input, "Flow"));
            node.AddPort(new GraphPort("Out", GraphPortDirection.Output, "Flow"));
            node.SetProperty("clip", "Idle");
            graph.AddNode(node);

            var other = new GraphNode("run", "State", new GraphVector2(200f, 20f));
            other.AddPort(new GraphPort("In", GraphPortDirection.Input, "Flow"));
            graph.AddNode(other);

            graph.AddEdge(new GraphEdge("idle", "Out", "run", "In", "e1"));

            var group = new GraphGroup("grp", "Locomotion");
            group.AddNode("idle");
            graph.AddGroup(group);
            return graph;
        }

        [Test]
        public void NewAsset_HasNoPayload()
        {
            Assert.That(_asset.HasPayload, Is.False);
            Assert.That(_asset.Load(), Is.Not.Null);
            Assert.That(_asset.Load().NodeCount, Is.EqualTo(0));
        }

        [Test]
        public void SetGraph_Load_PreservesStructure()
        {
            _asset.SetGraph(BuildGraph());

            Assert.That(_asset.HasPayload, Is.True);
            Assert.That(_asset.GraphTypeName, Does.Contain(nameof(GraphData)));

            GraphData restored = _asset.Load();
            Assert.That(restored.Id, Is.EqualTo("g1"));
            Assert.That(restored.NodeCount, Is.EqualTo(2));
            Assert.That(restored.EdgeCount, Is.EqualTo(1));
            Assert.That(restored.GroupCount, Is.EqualTo(1));
            Assert.That(restored.GetNode("idle").Position, Is.EqualTo(new GraphVector2(10f, 20f)));
            Assert.That(restored.Validate(out var error), Is.True, error);
        }

        [Test]
        public void SetGraph_Null_ClearsPayload()
        {
            _asset.SetGraph(BuildGraph());
            _asset.SetGraph(null);

            Assert.That(_asset.HasPayload, Is.False);
            Assert.That(_asset.GraphTypeName, Is.Null);
        }

        [Test]
        public void SetGraph_DerivedType_RestoresDerivedInstance()
        {
            var rig = new ControlRigGraph("rig1", "Rig");
            rig.AddControl(new ControlRigControl { Name = "root" });
            rig.AddControl(new ControlRigControl { Name = "hand", ParentIndex = 0, Space = ControlSpace.Bone, BoneIndex = 3 });
            rig.AddNode(new GraphNode("n1", "ControlRig.Sample"));

            _asset.SetGraph(rig);
            GraphData restored = _asset.Load();

            Assert.That(restored, Is.TypeOf<ControlRigGraph>());
            var restoredRig = (ControlRigGraph)restored;
            Assert.That(restoredRig.Controls.Count, Is.EqualTo(2));
            Assert.That(restoredRig.Controls[1].Space, Is.EqualTo(ControlSpace.Bone));
            Assert.That(restoredRig.Controls[1].BoneIndex, Is.EqualTo(3));
            Assert.That(restoredRig.NodeCount, Is.EqualTo(1));
            Assert.That(_asset.GraphTypeShortName, Is.EqualTo(nameof(ControlRigGraph)));
        }

        [Test]
        public void Roundtrip_RepeatedSaves_KeepLatestGraph()
        {
            _asset.SetGraph(BuildGraph());

            var updated = new GraphData("g2", "Updated");
            updated.AddNode(new GraphNode("only", "State"));
            _asset.SetGraph(updated);

            GraphData restored = _asset.Load();
            Assert.That(restored.Id, Is.EqualTo("g2"));
            Assert.That(restored.NodeCount, Is.EqualTo(1));
            Assert.That(restored.GetEdge("e1"), Is.Null);
        }

        [Test]
        public void SaveAsset_LoadAsset_RoundtripsThroughAssetDatabase()
        {
            const string folder = "Assets/HNAnimationGraphTemp";
            const string path = folder + "/TestGraph.asset";

            try
            {
                GraphAsset saved = GraphSerializationUtility.SaveAsset(BuildGraph(), path);
                Assert.That(saved, Is.Not.Null);

                GraphAsset loaded = GraphSerializationUtility.LoadAsset(path);
                Assert.That(loaded, Is.Not.Null);
                Assert.That(loaded.HasPayload, Is.True);

                GraphData restored = loaded.Load();
                Assert.That(restored.NodeCount, Is.EqualTo(2));
                Assert.That(restored.GetNode("run"), Is.Not.Null);
            }
            finally
            {
                AssetDatabase.DeleteAsset(folder);
                AssetDatabase.Refresh();
            }
        }

        [Test]
        public void ValidateExtension_ControlRigGraphWithControls_Passes()
        {
            var rig = new ControlRigGraph("rig2", "Rig");
            rig.AddControl(new ControlRigControl { Name = "root" });
            _asset.SetGraph(rig);

            var restored = (ControlRigGraph)_asset.Load();
            Assert.That(restored.Controls.Count, Is.EqualTo(1));
            Assert.That(restored.Validate(out var error), Is.True, error);
        }
    }
}
