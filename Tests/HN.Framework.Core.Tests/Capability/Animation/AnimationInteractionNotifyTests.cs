using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Montage;
using HN.Framework.Core.Level.Logic.Animation.Rig;
using NUnit.Framework;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 交互 IK 与 Montage 通知联动测试（文档 20）。
    /// </summary>
    [TestFixture]
    public class AnimationInteractionNotifyTests
    {
        private static AnimationLogicInstance CreateInstance(out AnimationMontageDef montage, string payload)
        {
            var idle = new AnimationStateDef
            {
                Hash = AnimationHash.Compute("idle"),
                Name = "idle",
                Duration = 1d,
            };

            var machine = new AnimationStateMachineDef { Name = "interaction", DefaultStateHash = idle.Hash };
            machine.AddState(idle);

            var instance = new AnimationLogicInstance(1);
            instance.SetDefinition(machine);

            montage = new AnimationMontageDef
            {
                Hash = AnimationHash.Compute("grab"),
                Name = "grab",
                Duration = 1d,
            };
            montage.AddNotify(0.5d, AnimationHash.Compute("ik.reach"), payload);
            return instance;
        }

        [Test]
        public void Parse_ValidPayload_ReturnsRequest()
        {
            Assert.That(InteractionIKRequest.TryParse("ik:4660:1.5,-2,3", out InteractionIKRequest request),
                Is.True);
            Assert.That(request.GoalHash, Is.EqualTo(4660));
            Assert.That(request.TargetPosition.X, Is.EqualTo(1.5d));
            Assert.That(request.TargetPosition.Y, Is.EqualTo(-2d));
            Assert.That(request.TargetPosition.Z, Is.EqualTo(3d));
            Assert.That(request.BlendInTime, Is.EqualTo(0.1d));
        }

        [Test]
        public void Parse_OptionalTimes_AreApplied()
        {
            Assert.That(InteractionIKRequest.TryParse("ik:7:0,0,0:0.2,0.4,0.3",
                out InteractionIKRequest request), Is.True);
            Assert.That(request.BlendInTime, Is.EqualTo(0.2d));
            Assert.That(request.HoldTime, Is.EqualTo(0.4d));
            Assert.That(request.BlendOutTime, Is.EqualTo(0.3d));
        }

        [Test]
        public void Parse_InvalidPayloads_ReturnFalse()
        {
            Assert.That(InteractionIKRequest.TryParse(null, out _), Is.False);
            Assert.That(InteractionIKRequest.TryParse("", out _), Is.False);
            Assert.That(InteractionIKRequest.TryParse("hit:1,2,3", out _), Is.False);
            Assert.That(InteractionIKRequest.TryParse("ik:abc:1,2,3", out _), Is.False);
            Assert.That(InteractionIKRequest.TryParse("ik:1:1,2", out _), Is.False);
        }

        [Test]
        public void MontageNotify_StartsInteractionIK()
        {
            AnimationLogicInstance instance = CreateInstance(out AnimationMontageDef montage, "ik:4660:1,2,3");
            Assert.That(instance.PlayMontage(montage), Is.True);

            for (int i = 0; i < 15; i++)
            {
                instance.Tick(0.04d);
            }

            Assert.That(instance.InteractionIK.IsActive, Is.True);
            Assert.That(instance.InteractionIK.GoalHash, Is.EqualTo(4660));
            Assert.That(instance.InteractionIK.TryGetGoal(4660, out AnimationVector position, out double weight),
                Is.True);
            Assert.That(position.Y, Is.EqualTo(2d));
            Assert.That(weight, Is.GreaterThan(0d));
        }

        [Test]
        public void MontageNotify_NonIkPayload_IsIgnored()
        {
            AnimationLogicInstance instance = CreateInstance(out AnimationMontageDef montage, "sound:footstep");
            instance.PlayMontage(montage);

            for (int i = 0; i < 15; i++)
            {
                instance.Tick(0.04d);
            }

            Assert.That(instance.InteractionIK.IsActive, Is.False);
        }

        [Test]
        public void Reset_ClearsInteractionIK()
        {
            AnimationLogicInstance instance = CreateInstance(out AnimationMontageDef montage, "ik:4660:1,2,3");
            instance.PlayMontage(montage);
            for (int i = 0; i < 15; i++)
            {
                instance.Tick(0.04d);
            }

            instance.Reset();

            Assert.That(instance.InteractionIK.IsActive, Is.False);
            Assert.That(instance.InteractionIK.Weight, Is.EqualTo(0d));
        }
    }
}
