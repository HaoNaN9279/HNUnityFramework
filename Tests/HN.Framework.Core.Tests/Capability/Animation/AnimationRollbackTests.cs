using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Net;
using NUnit.Framework;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 确定性回滚缓冲测试（文档 19）。
    /// </summary>
    [TestFixture]
    public class AnimationRollbackTests
    {
        private static AnimationLogicInstance CreateInstance(out int idleHash, out int attackHash)
        {
            var idle = new AnimationStateDef
            {
                Hash = AnimationHash.Compute("idle"),
                Name = "idle",
                Duration = 1d,
            };
            var attack = new AnimationStateDef
            {
                Hash = AnimationHash.Compute("attack"),
                Name = "attack",
                Duration = 0.5d,
                Loop = false,
            };

            var machine = new AnimationStateMachineDef { Name = "rollback", DefaultStateHash = idle.Hash };
            machine.AddState(idle);
            machine.AddState(attack);

            idleHash = idle.Hash;
            attackHash = attack.Hash;

            var instance = new AnimationLogicInstance(1);
            instance.SetDefinition(machine);
            return instance;
        }

        [Test]
        public void Capture_StoresCurrentState()
        {
            AnimationLogicInstance instance = CreateInstance(out int idleHash, out _);
            instance.Tick(0.25d);

            var buffer = new AnimationRollbackBuffer();
            buffer.Capture(instance, 12UL);

            Assert.That(buffer.Count, Is.EqualTo(1));
            Assert.That(buffer.TryGet(12UL, out AnimationRollbackFrame frame), Is.True);
            Assert.That(frame.StateHash, Is.EqualTo(idleHash));
            Assert.That(frame.NormalizedTime, Is.EqualTo(0.25d).Within(1e-9));
            Assert.That(frame.LogicFrame, Is.EqualTo(12UL));
        }

        [Test]
        public void Capture_SameFrameOverwritesLast()
        {
            AnimationLogicInstance instance = CreateInstance(out _, out _);
            var buffer = new AnimationRollbackBuffer();
            buffer.Capture(instance, 5UL);

            instance.Tick(0.5d);
            buffer.Capture(instance, 5UL);

            Assert.That(buffer.Count, Is.EqualTo(1));
            buffer.TryGet(5UL, out AnimationRollbackFrame frame);
            Assert.That(frame.NormalizedTime, Is.EqualTo(0.5d).Within(1e-9));
        }

        [Test]
        public void Capacity_DropsOldestFrames()
        {
            AnimationLogicInstance instance = CreateInstance(out _, out _);
            var buffer = new AnimationRollbackBuffer(3);
            for (int i = 1; i <= 5; i++)
            {
                buffer.Capture(instance, (ulong)i);
            }

            Assert.That(buffer.Count, Is.EqualTo(3));
            Assert.That(buffer.OldestFrame, Is.EqualTo(3UL));
            Assert.That(buffer.NewestFrame, Is.EqualTo(5UL));
            Assert.That(buffer.TryGet(1UL, out _), Is.False);
        }

        [Test]
        public void Restore_RollsBackStateAndPhase()
        {
            AnimationLogicInstance instance = CreateInstance(out int idleHash, out int attackHash);
            instance.Tick(0.4d);

            var buffer = new AnimationRollbackBuffer();
            buffer.Capture(instance, 10UL);

            instance.RequestState(attackHash, 0, 0d, AnimationTransitionPolicy.None);
            instance.Tick(0d);
            instance.Tick(0.2d);
            Assert.That(instance.CurrentStateHash, Is.EqualTo(attackHash));

            Assert.That(buffer.Restore(10UL, instance), Is.True);
            Assert.That(instance.CurrentStateHash, Is.EqualTo(idleHash));
            Assert.That(instance.NormalizedTime, Is.EqualTo(0.4d).Within(1e-6));
        }

        [Test]
        public void Restore_UnknownFrame_ReturnsFalse()
        {
            AnimationLogicInstance instance = CreateInstance(out _, out _);
            var buffer = new AnimationRollbackBuffer();

            Assert.That(buffer.Restore(99UL, instance), Is.False);
        }

        [Test]
        public void Restore_NullInstance_ReturnsFalse()
        {
            var buffer = new AnimationRollbackBuffer();
            buffer.Capture(null, 1UL);

            Assert.That(buffer.Restore(1UL, null), Is.False);
            Assert.That(buffer.Count, Is.EqualTo(0));
        }

        [Test]
        public void Apply_UnknownState_ReturnsFalse()
        {
            AnimationLogicInstance instance = CreateInstance(out _, out _);
            var frame = new AnimationRollbackFrame
            {
                LogicFrame = 1UL,
                StateHash = AnimationHash.Compute("missing"),
                NormalizedTime = 0.5d,
                Speed = 1d,
            };

            Assert.That(AnimationRollbackBuffer.Apply(in frame, instance), Is.False);
        }

        [Test]
        public void Clear_EmptiesBuffer()
        {
            AnimationLogicInstance instance = CreateInstance(out _, out _);
            var buffer = new AnimationRollbackBuffer();
            buffer.Capture(instance, 1UL);
            buffer.Capture(instance, 2UL);

            buffer.Clear();

            Assert.That(buffer.Count, Is.EqualTo(0));
            Assert.That(buffer.NewestFrame, Is.EqualTo(0UL));
        }
    }
}
