using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.ControlRig;
using HN.Framework.Core.Level.Logic.Animation.Rig;
using HN.Framework.Editor.Animation.ControlRig;
using HN.Framework.Editor.Animation.Rig;
using NUnit.Framework;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Editor.Animation
{
    /// <summary>
    /// IK Rig / ControlRig 编辑资产测试（文档 16、21 的 Editor 部分）。
    /// </summary>
    [TestFixture]
    public class AnimationRigAssetTests
    {
        private static readonly List<Object> Created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < Created.Count; i++)
            {
                if (Created[i] != null)
                {
                    Object.DestroyImmediate(Created[i]);
                }
            }

            Created.Clear();
        }

        private static T Track<T>(T value) where T : Object
        {
            Created.Add(value);
            return value;
        }

        #region IK Rig

        [Test]
        public void IkRig_BuildRig_MapsChainsAndGoals()
        {
            AnimationIKRigAsset asset = Track(ScriptableObject.CreateInstance<AnimationIKRigAsset>());
            asset.name = "humanoid";
            asset.AddChain(new AnimationIKRigAsset.ChainEntry
            {
                Name = "leftArm",
                StartBone = 10,
                EndBone = 12,
                Solver = IKSolverKind.TwoBone,
                Tier = AnimationBoneLodTier.Secondary,
                Required = true,
                PoleVector = new Vector3(0f, 0f, 1f),
            });
            asset.AddGoal(new AnimationIKRigAsset.GoalEntry
            {
                Name = "handLeft",
                ChainIndex = 0,
                Weight = 0.75f,
                DefaultPosition = new Vector3(1f, 2f, 3f),
            });

            IKRigDef rig = asset.BuildRig();

            Assert.That(rig.Name, Is.EqualTo("humanoid"));
            Assert.That(rig.Chains.Count, Is.EqualTo(1));
            Assert.That(rig.Chains[0].Solver, Is.EqualTo(IKSolverKind.TwoBone));
            Assert.That(rig.Chains[0].Tier, Is.EqualTo(AnimationBoneLodTier.Secondary));
            Assert.That(rig.Chains[0].PoleVector.Z, Is.EqualTo(1d).Within(1e-6));
            Assert.That(rig.Goals.Count, Is.EqualTo(1));
            Assert.That(rig.Goals[0].Hash, Is.EqualTo(AnimationHash.Compute("handLeft")));
            Assert.That(rig.Goals[0].Weight, Is.EqualTo(0.75d).Within(1e-6));
            Assert.That(rig.GetGoal(AnimationHash.Compute("handLeft")), Is.Not.Null);
        }

        [Test]
        public void IkRig_Validate_ReportsTwoBoneSpanAndGoalIndex()
        {
            AnimationIKRigAsset asset = Track(ScriptableObject.CreateInstance<AnimationIKRigAsset>());
            asset.AddChain(new AnimationIKRigAsset.ChainEntry
            {
                Name = "arm",
                StartBone = 0,
                EndBone = 5,
                Solver = IKSolverKind.TwoBone,
            });
            asset.AddGoal(new AnimationIKRigAsset.GoalEntry { Name = "goal", ChainIndex = 3 });

            List<string> problems = asset.Validate();

            Assert.That(problems, Has.Some.Contains("TwoBone"));
            Assert.That(problems, Has.Some.Contains("越界"));
        }

        [Test]
        public void IkRig_RemoveChain_RemapsGoalIndices()
        {
            AnimationIKRigAsset asset = Track(ScriptableObject.CreateInstance<AnimationIKRigAsset>());
            asset.AddChain(new AnimationIKRigAsset.ChainEntry { Name = "a", EndBone = 2 });
            asset.AddChain(new AnimationIKRigAsset.ChainEntry { Name = "b", EndBone = 2 });
            asset.AddGoal(new AnimationIKRigAsset.GoalEntry { Name = "g0", ChainIndex = 0 });
            asset.AddGoal(new AnimationIKRigAsset.GoalEntry { Name = "g1", ChainIndex = 1 });

            asset.RemoveChain(0);

            Assert.That(asset.Goals[0].ChainIndex, Is.EqualTo(0));
            Assert.That(asset.Goals[1].ChainIndex, Is.EqualTo(0));
        }

        #endregion

        #region ControlRig

        [Test]
        public void ControlRig_BuildGraph_CreatesHierarchyAndRotation()
        {
            AnimationControlRigAsset asset = Track(ScriptableObject.CreateInstance<AnimationControlRigAsset>());
            asset.RigId = "rig.id";
            asset.AddControl(new AnimationControlRigAsset.ControlEntry
            {
                Name = "root",
                ParentIndex = -1,
                Space = ControlSpace.World,
                LocalPosition = new Vector3(1f, 2f, 3f),
                LocalEulerAngles = new Vector3(0f, 90f, 0f),
                Visible = true,
            });
            asset.AddControl(new AnimationControlRigAsset.ControlEntry
            {
                Name = "child",
                ParentIndex = 0,
                Space = ControlSpace.Parent,
            });

            ControlRigGraph graph = asset.BuildGraph();

            Assert.That(graph.Id, Is.EqualTo("rig.id"));
            Assert.That(graph.Controls.Count, Is.EqualTo(2));
            Assert.That(graph.Controls[0].LocalPosition.Y, Is.EqualTo(2d).Within(1e-5));
            Assert.That(graph.Controls[1].ParentIndex, Is.EqualTo(0));
            Assert.That(graph.Controls[1].Space, Is.EqualTo(ControlSpace.Parent));

            // 绕 Y 90° 的单位向量旋转
            var forward = new AnimationVector(0d, 0d, 1d);
            AnimationQuaternion rotation = graph.Controls[0].LocalRotation;
            AnimationVector rotated = AnimationQuaternion.Rotate(rotation, forward);
            Assert.That(rotated.X, Is.EqualTo(1d).Within(1e-5));
        }

        [Test]
        public void ControlRig_Validate_ReportsSelfParentAndDuplicates()
        {
            AnimationControlRigAsset asset = Track(ScriptableObject.CreateInstance<AnimationControlRigAsset>());
            asset.AddControl(new AnimationControlRigAsset.ControlEntry { Name = "same", ParentIndex = 0 });
            asset.AddControl(new AnimationControlRigAsset.ControlEntry { Name = "same", ParentIndex = 7 });

            List<string> problems = asset.Validate();

            Assert.That(problems, Has.Some.Contains("父级指向自身"));
            Assert.That(problems, Has.Some.Contains("越界"));
            Assert.That(problems, Has.Some.Contains("重复"));
        }

        [Test]
        public void ControlRig_RemoveControl_ReindexesChildren()
        {
            AnimationControlRigAsset asset = Track(ScriptableObject.CreateInstance<AnimationControlRigAsset>());
            asset.AddControl(new AnimationControlRigAsset.ControlEntry { Name = "a", ParentIndex = -1 });
            asset.AddControl(new AnimationControlRigAsset.ControlEntry { Name = "b", ParentIndex = -1 });
            asset.AddControl(new AnimationControlRigAsset.ControlEntry { Name = "c", ParentIndex = 1 });

            asset.RemoveControl(0);

            Assert.That(asset.Controls[1].Name, Is.EqualTo("c"));
            Assert.That(asset.Controls[1].ParentIndex, Is.EqualTo(0));
        }

        #endregion
    }
}
