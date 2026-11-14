using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Montage;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 逻辑动画实例与动画逻辑系统的单元测试。
    /// </summary>
    [TestFixture]
    public class AnimationLogicInstanceTests
    {
        #region 实例基础行为

        [Test]
        public void Instance_StartsAtDefaultState()
        {
            AnimationStateMachineDef machine = CreateMachine(out AnimationStateDef idle, out _);
            var system = new AnimationLogicSystem();

            AnimationLogicInstance instance = system.Create(machine);

            Assert.That(instance.CurrentStateHash, Is.EqualTo(idle.Hash));
            Assert.That(instance.NormalizedTime, Is.EqualTo(0d).Within(1e-9d));
            Assert.That(instance.Snapshot.DominantStateHash, Is.EqualTo(idle.Hash));
        }

        [Test]
        public void Instance_Tick_AdvancesNormalizedTime()
        {
            AnimationStateMachineDef machine = CreateMachine(out _, out _);
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            instance.Tick(0.25d);

            Assert.That(instance.NormalizedTime, Is.EqualTo(0.25d).Within(1e-9d));
            Assert.That(instance.Snapshot.NormalizedTime, Is.EqualTo(0.25d).Within(1e-9d));
        }

        [Test]
        public void Instance_LoopState_WrapsNormalizedTime()
        {
            AnimationStateMachineDef machine = CreateMachine(out _, out _);
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            instance.Tick(1.25d);

            Assert.That(instance.NormalizedTime, Is.EqualTo(0.25d).Within(1e-9d));
            Assert.That(instance.IsStateFinished, Is.False);
        }

        [Test]
        public void Instance_NonLoopState_FinishesAtEnd()
        {
            var machine = new AnimationStateMachineDef
            {
                Hash = AnimationHash.Compute("finish_machine"),
                Name = "finish",
            };
            var oneShot = new AnimationStateDef
            {
                Hash = AnimationHash.Compute("oneshot"),
                Name = "oneshot",
                Duration = 1d,
                Loop = false,
            };
            machine.AddState(oneShot);
            machine.DefaultStateHash = oneShot.Hash;

            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            instance.Tick(2d);

            Assert.That(instance.IsStateFinished, Is.True);
            Assert.That(instance.NormalizedTime, Is.EqualTo(1d).Within(1e-9d));
        }

        #endregion

        #region 状态转换

        [Test]
        public void Instance_Transition_FollowsCondition()
        {
            AnimationStateMachineDef machine = CreateMachine(out AnimationStateDef idle, out AnimationStateDef walk);
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            instance.World = new AnimationWorldSnapshot
            {
                Velocity = new AnimationVector(6d, 0d, 0d),
                Grounded = true,
            };
            instance.Tick(0.1d);

            Assert.That(instance.CurrentStateHash, Is.EqualTo(walk.Hash));
        }

        [Test]
        public void Instance_CrossFade_ProducesTwoLayers()
        {
            AnimationStateMachineDef machine = CreateCrossFadeMachine(out AnimationStateDef idle, out AnimationStateDef walk);
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            instance.Tick(0.1d);

            Assert.That(instance.CurrentStateHash, Is.EqualTo(walk.Hash));
            Assert.That(instance.Snapshot.IsTransitioning, Is.True);
            Assert.That(instance.Snapshot.PreviousStateHash, Is.EqualTo(idle.Hash));
            Assert.That(instance.Snapshot.Layers.Count, Is.EqualTo(2));

            double weightSum = instance.Snapshot.Layers[0].Weight + instance.Snapshot.Layers[1].Weight;
            Assert.That(weightSum, Is.EqualTo(1d).Within(1e-9d));
            Assert.That(instance.Snapshot.TransitionProgress, Is.EqualTo(0.5d).Within(1e-6d));
        }

        [Test]
        public void Instance_LowPriorityRequest_IsIgnored()
        {
            AnimationStateMachineDef machine = CreateMachine(out AnimationStateDef idle, out AnimationStateDef walk);
            walk.Priority = 5;
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            instance.World = new AnimationWorldSnapshot { Velocity = new AnimationVector(6d, 0d, 0d) };
            instance.Tick(0.1d);
            Assert.That(instance.CurrentStateHash, Is.EqualTo(walk.Hash));

            instance.RequestState(idle.Hash, 0);
            instance.Tick(0.1d);

            Assert.That(instance.CurrentStateHash, Is.EqualTo(walk.Hash));
        }

        [Test]
        public void Instance_Restart_AllowsSameStateRepriority()
        {
            AnimationStateMachineDef machine = CreateMachine(out AnimationStateDef idle, out _);
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            instance.Tick(0.4d);
            bool accepted = instance.RequestState(idle.Hash, 0, restart: true);
            instance.Tick(0.01d);

            Assert.That(accepted, Is.True);
            Assert.That(instance.NormalizedTime, Is.EqualTo(0.01d).Within(1e-9d));
        }

        #endregion

        #region 事件与运动意图

        [Test]
        public void Instance_StateEvent_FiresOnce()
        {
            AnimationStateMachineDef machine = CreateMachine(out _, out _);
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            instance.Tick(0.6d);
            int firedCount = instance.Snapshot.Events.Count;

            instance.Tick(0.1d);

            Assert.That(firedCount, Is.EqualTo(1));
            Assert.That(instance.Snapshot.Events.Count, Is.EqualTo(0));
        }

        [Test]
        public void Instance_RootMotion_ProducesMotionIntent()
        {
            AnimationStateMachineDef machine = CreateWalkMachine(out AnimationStateDef walk);
            walk.RootMotionDelta = new AnimationVector(1d, 0d, 0d);
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            instance.Tick(0.1d);
            MotionIntent intent = instance.ConsumeMotionIntent();

            Assert.That(intent.HasMotion, Is.True);
            Assert.That(intent.RootDelta.X, Is.EqualTo(0.1d).Within(1e-9d));
            Assert.That(instance.MotionIntent.HasMotion, Is.False);
        }

        [Test]
        public void Instance_CulledLod_DoesNotAdvance()
        {
            AnimationStateMachineDef machine = CreateMachine(out _, out _);
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            instance.Tick(0.2d);
            instance.SetLodLevel(AnimationLodLevel.Culled);
            instance.Tick(0.5d);

            Assert.That(instance.NormalizedTime, Is.EqualTo(0.2d).Within(1e-9d));
            Assert.That(instance.Snapshot.LodLevel, Is.EqualTo(AnimationLodLevel.Culled));
        }

        #endregion

        #region Montage

        [Test]
        public void Instance_PlayMontage_ReportsInSnapshot()
        {
            AnimationStateMachineDef machine = CreateMachine(out _, out _);
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(machine);

            var montage = new AnimationMontageDef
            {
                Hash = AnimationHash.Compute("attack"),
                Name = "attack",
                Duration = 1d,
                Slot = AnimationMontageSlot.UpperBody,
                Priority = 3,
                BlendInTime = 0d,
                BlendOutTime = 0d,
            };

            Assert.That(instance.PlayMontage(montage), Is.True);

            instance.Tick(0.2d);

            Assert.That(instance.Snapshot.Montages.Count, Is.EqualTo(1));
            Assert.That(instance.Snapshot.Montages[0].MontageHash, Is.EqualTo(montage.Hash));
            Assert.That(instance.Snapshot.Montages[0].NormalizedTime, Is.EqualTo(0.2d).Within(1e-9d));
            Assert.That(instance.Snapshot.Montages[0].Slot, Is.EqualTo(AnimationMontageSlot.UpperBody));
        }

        #endregion

        #region 系统调度

        [Test]
        public void System_CreateAndUnregister_TracksCount()
        {
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(CreateMachine(out _, out _));

            Assert.That(system.Count, Is.EqualTo(1));
            Assert.That(system.Unregister(instance), Is.True);
            Assert.That(system.Count, Is.EqualTo(0));
        }

        [Test]
        public void System_TryGetPhase_ReturnsCurrentPhase()
        {
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(CreateMachine(out _, out _));
            instance.Tick(0.3d);

            bool found = system.TryGetPhase(instance.CurrentStateHash, out double phase);

            Assert.That(found, Is.True);
            Assert.That(phase, Is.EqualTo(0.3d).Within(1e-9d));
        }

        [Test]
        public void System_ThrottledLod_TicksEveryOtherFrame()
        {
            var system = new AnimationLogicSystem();
            AnimationLogicInstance instance = system.Create(CreateMachine(out _, out _));
            instance.SetLodLevel(AnimationLodLevel.Reduced);

            HN.Framework.Core.Driver.Common.HNLogicTime.SetFrameDelta(0.1d);
            try
            {
                system.Tick();
                system.Tick();

                Assert.That(instance.NormalizedTime, Is.EqualTo(0.2d).Within(1e-9d));
            }
            finally
            {
                HN.Framework.Core.Driver.Common.HNLogicTime.SetFrameDelta(0d);
            }
        }

        #endregion

        #region 辅助构造

        private static AnimationStateMachineDef CreateMachine(out AnimationStateDef idle, out AnimationStateDef walk)
        {
            var machine = new AnimationStateMachineDef
            {
                Hash = AnimationHash.Compute("test_machine"),
                Name = "test_machine",
            };

            idle = new AnimationStateDef
            {
                Hash = AnimationHash.Compute("idle"),
                Name = "idle",
                Duration = 1d,
                Loop = true,
            };
            idle.AddEvent(0.5d, 777, "step", true);
            idle.Transitions.Add(AnimationTransitionDef.Create(
                AnimationHash.Compute("walk"),
                AnimationCondition.Value(AnimationConditionKind.SpeedAbove, 5d)));

            walk = new AnimationStateDef
            {
                Hash = AnimationHash.Compute("walk"),
                Name = "walk",
                Duration = 1d,
                Loop = true,
            };

            machine.AddState(idle);
            machine.AddState(walk);
            machine.DefaultStateHash = idle.Hash;
            return machine;
        }

        private static AnimationStateMachineDef CreateCrossFadeMachine(out AnimationStateDef idle, out AnimationStateDef walk)
        {
            AnimationStateMachineDef machine = CreateMachine(out idle, out walk);
            AnimationTransitionDef transition = idle.Transitions[0];
            transition.Policy = AnimationTransitionPolicy.CrossFade;
            transition.Duration = 0.2d;
            transition.Condition = AnimationCondition.Always;
            return machine;
        }

        private static AnimationStateMachineDef CreateWalkMachine(out AnimationStateDef walk)
        {
            var machine = new AnimationStateMachineDef
            {
                Hash = AnimationHash.Compute("walk_machine"),
                Name = "walk_machine",
            };

            walk = new AnimationStateDef
            {
                Hash = AnimationHash.Compute("walk_only"),
                Name = "walk_only",
                Duration = 1d,
                Loop = true,
            };

            machine.AddState(walk);
            machine.DefaultStateHash = walk.Hash;
            return machine;
        }

        #endregion
    }
}
