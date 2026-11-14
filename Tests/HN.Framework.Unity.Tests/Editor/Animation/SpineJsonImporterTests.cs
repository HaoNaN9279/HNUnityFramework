using System;
using HN.Framework.Core.Level.Logic.Animation.Skeleton2D;
using HN.Framework.Editor.Animation.Skeleton2D;
using NUnit.Framework;
using CoreAnimation = HN.Framework.Core.Level.Logic.Animation;

namespace HN.Framework.Unity.Tests.Editor.Animation
{
    /// <summary>
    /// Spine JSON 导入器测试（文档 06 导入契约）。
    /// </summary>
    [TestFixture]
    public class SpineJsonImporterTests
    {
        private const string SampleJson = @"{
  ""skeleton"": { ""spine"": ""3.8"" },
  ""bones"": [
    { ""name"": ""root"", ""x"": 1, ""y"": 2 },
    { ""name"": ""arm"", ""parent"": ""root"", ""rotation"": 15 }
  ],
  ""slots"": [
    { ""name"": ""body"", ""bone"": ""root"", ""attachment"": ""tri"" }
  ],
  ""skins"": [
    {
      ""name"": ""default"",
      ""attachments"": {
        ""body"": {
          ""tri"": { ""type"": ""mesh"", ""vertices"": [0, 0, 1, 0, 0, 1], ""triangles"": [0, 1, 2], ""uvs"": [] }
        }
      }
    }
  ],
  ""animations"": {
    ""walk"": {
      ""bones"": {
        ""arm"": { ""rotate"": [ { ""time"": 0, ""angle"": 0 }, { ""time"": 1, ""angle"": 90 } ] }
      }
    }
  }
}";

        [Test]
        public void Import_Bones_KeepsHierarchyAndBindValues()
        {
            var importer = new SpineJsonImporter();
            Skeleton2DData data = importer.Import(SampleJson);

            Assert.That(data.Bones.Count, Is.EqualTo(2));
            Assert.That(data.Bones[0].Name, Is.EqualTo("root"));
            Assert.That(data.Bones[0].X, Is.EqualTo(1d).Within(1e-9));
            Assert.That(data.Bones[0].BindY, Is.EqualTo(2d).Within(1e-9));
            Assert.That(data.Bones[1].ParentIndex, Is.EqualTo(0));
            Assert.That(data.Bones[1].Rotation, Is.EqualTo(15d).Within(1e-9));
        }

        [Test]
        public void Import_Slot_CreatesMeshAttachment()
        {
            var importer = new SpineJsonImporter();
            Skeleton2DData data = importer.Import(SampleJson);

            Assert.That(data.Slots.Count, Is.EqualTo(1));
            Assert.That(data.Slots[0].AttachmentIndex, Is.EqualTo(0));
            Assert.That(data.Slots[0].DrawOrder, Is.EqualTo(0));
            Assert.That(data.Attachments.Count, Is.EqualTo(1));
            Assert.That(data.Attachments[0].VertexCount, Is.EqualTo(3));
            Assert.That(data.Attachments[0].Vertices[2], Is.EqualTo(1d).Within(1e-9));
            Assert.That(data.Attachments[0].Bones[0], Is.EqualTo(0));
            Assert.That(data.Attachments[0].Weights[0], Is.EqualTo(1d).Within(1e-9));
        }

        [Test]
        public void Import_Animation_MapsRotateTimeline()
        {
            var importer = new SpineJsonImporter();
            Skeleton2DData data = importer.Import(SampleJson);

            Assert.That(data.Animations.Count, Is.EqualTo(1));
            Skeleton2DAnimation animation = data.Animations[0];
            Assert.That(animation.Hash, Is.EqualTo(CoreAnimation.AnimationHash.Compute("walk")));
            Assert.That(animation.Duration, Is.EqualTo(1d).Within(1e-9));
            Assert.That(animation.Timelines.Count, Is.EqualTo(1));

            Skeleton2DTimeline timeline = animation.Timelines[0];
            Assert.That(timeline.Type, Is.EqualTo(Skeleton2DTimelineType.Rotate));
            Assert.That(timeline.TargetIndex, Is.EqualTo(1));
            Assert.That(timeline.Sample(0.5d), Is.EqualTo(45d).Within(1e-9));
        }

        [Test]
        public void Import_WeightedMesh_ResolvesPerVertexBones()
        {
            const string weightedJson = @"{
  ""skeleton"": { ""spine"": ""3.8"" },
  ""bones"": [
    { ""name"": ""root"" },
    { ""name"": ""hand"" }
  ],
  ""slots"": [
    { ""name"": ""body"", ""bone"": ""root"", ""attachment"": ""quad"" }
  ],
  ""skins"": [
    {
      ""name"": ""default"",
      ""attachments"": {
        ""body"": {
          ""quad"": {
            ""type"": ""mesh"",
            ""uvs"": [0, 0, 1, 0, 0, 1],
            ""triangles"": [0, 1, 2],
            ""bones"": [""root"", ""hand""],
            ""vertices"": [2, 0, 0.25, 1, 0.75, 10, 20]
          }
        }
      }
    }
  ]
}";

            var importer = new SpineJsonImporter();
            Skeleton2DData data = importer.Import(weightedJson);

            Assert.That(data.Attachments.Count, Is.EqualTo(1));
            Skeleton2DMeshAttachment mesh = data.Attachments[0];
            Assert.That(mesh.VertexCount, Is.EqualTo(1));
            Assert.That(mesh.Vertices[0], Is.EqualTo(10d).Within(1e-9));
            Assert.That(mesh.Vertices[1], Is.EqualTo(20d).Within(1e-9));
            Assert.That(mesh.Bones[0], Is.EqualTo(0));
            Assert.That(mesh.Bones[1], Is.EqualTo(1));
            Assert.That(mesh.Weights[0], Is.EqualTo(0.25d).Within(1e-9));
            Assert.That(mesh.Weights[1], Is.EqualTo(0.75d).Within(1e-9));
        }

        [Test]
        public void Import_RigidMesh_KeepsSingleBoneWeights()
        {
            var importer = new SpineJsonImporter();
            Skeleton2DData data = importer.Import(SampleJson);

            Assert.That(data.Attachments[0].Bones[4], Is.EqualTo(0));
            Assert.That(data.Attachments[0].Weights[4], Is.EqualTo(1d).Within(1e-9));
        }

        [Test]
        public void Import_EmptySource_Throws()
        {
            var importer = new SpineJsonImporter();

            Assert.Throws<ArgumentException>(() => importer.Import(string.Empty));
        }

        [Test]
        public void Import_MinimalDocument_ProducesEmptyData()
        {
            var importer = new SpineJsonImporter();
            Skeleton2DData data = importer.Import("{ }");

            Assert.That(data.Bones.Count, Is.EqualTo(0));
            Assert.That(data.Animations.Count, Is.EqualTo(0));
        }
    }
}
