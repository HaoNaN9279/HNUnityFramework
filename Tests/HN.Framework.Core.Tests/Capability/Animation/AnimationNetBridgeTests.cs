using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Net;
using NUnit.Framework;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 网络状态桥测试（文档 19：15Hz 发送、相位外推、远端重建）。
    /// </summary>
    [TestFixture]
    public class AnimationNetBridgeTests
    {
        private AnimationLogicSystem _system;
        private AnimationLogicInstance _instance;
        private AnimationNetBridge _bridge;
        private AnimationStateMachineDef _machine;

        [SetUp]
        public void SetUp()
        {
            _system = new AnimationLogicSystem();
            _machine = CreateMachine();
            _instance = _system.Create(_machine);
            _bridge = new AnimationNetBridge(_instance);
        }

        [TearDown]
        public void TearDown()
        {
            _system.Clear();
        }

        [Test]
        public void TrySend_FirstFrame_ProducesQuantizedState()
        {
            _instance.Tick(0d);

            bool sent = _bridge.TrySend(0d, out AnimationNetState state);

            Assert.That(sent, Is.True);
            Assert.That(state.StateHash, Is.EqualTo((ushort)(AnimationHash.Compute("idle") & 0xFFFF)));
            Assert.That(state.Loop, Is.True);
        }

        [Test]
        public void TrySend_UnchangedWithinInterval_IsSkipped()
        {
            _instance.Tick(0d);
            Assert.That(_bridge.TrySend(0d, out _), Is.True);

            Assert.That(_bridge.TrySend(0.01d, out _), Is.False);
            Assert.That(_bridge.TrySend(0.01d, out _), Is.False);
        }

        [Test]
        public void TrySend_StateChange_SendsImmediately()
        {
            _instance.Tick(0d);
            _bridge.TrySend(0d, out _);

            _instance.RequestState(AnimationHash.Compute("walk"));
            _instance.Tick(0d);

            Assert.That(_bridge.TrySend(0.001d, out AnimationNetState state), Is.True);
            Assert.That(state.StateHash, Is.EqualTo((ushort)(AnimationHash.Compute("walk") & 0xFFFF)));
        }

        [Test]
        public void ApplyRemote_SwitchesStateAndSetsPhase()
        {
            var remote = _system.Create(_machine);
            var bridge = new AnimationNetBridge(remote);

            var state = new AnimationNetState
            {
                StateHash = (ushort)(AnimationHash.Compute("walk") & 0xFFFF),
                NormalizedTime = (ushort)(0.5d * 65535d),
                Speed = 64,
                Flags = 2,
            };

            bool switched = bridge.ApplyRemote(state, 0d);

            Assert.That(switched, Is.True);
            Assert.That(remote.CurrentStateHash, Is.EqualTo(AnimationHash.Compute("walk")));
            Assert.That(remote.NormalizedTime, Is.EqualTo(0.5d).Within(1e-3));
        }

        [Test]
        public void ApplyRemote_ExtrapolatesPhaseBySpeed()
        {
            var remote = _system.Create(_machine);
            var bridge = new AnimationNetBridge(remote);
            var state = new AnimationNetState
            {
                StateHash = (ushort)(AnimationHash.Compute("idle") & 0xFFFF),
                NormalizedTime = (ushort)(0.5d * 65535d),
                Speed = 64,
                Flags = 2,
            };

            bridge.ApplyRemote(state, 0.1d);

            Assert.That(remote.NormalizedTime, Is.EqualTo(0.6d).Within(1e-3));
        }

        [Test]
        public void ApplyRemote_LongGap_ClampsStep()
        {
            var remote = _system.Create(_machine);
            var bridge = new AnimationNetBridge(remote) { MaxExtrapolationStep = 0.1d };
            var state = new AnimationNetState
            {
                StateHash = (ushort)(AnimationHash.Compute("idle") & 0xFFFF),
                NormalizedTime = 0,
                Speed = 64,
                Flags = 2,
            };

            bridge.ApplyRemote(state, 5d);

            Assert.That(remote.NormalizedTime, Is.EqualTo(0.1d).Within(1e-3));
        }

        [Test]
        public void ApplyRemote_UnknownStateHash_KeepsCurrentState()
        {
            var remote = _system.Create(_machine);
            remote.Tick(0d);
            var bridge = new AnimationNetBridge(remote);
            var state = new AnimationNetState
            {
                StateHash = 0xFFFF,
                NormalizedTime = 0,
                Speed = 64,
                Flags = 0,
            };

            bool switched = bridge.ApplyRemote(state, 0d);

            Assert.That(switched, Is.False);
            Assert.That(remote.CurrentStateHash, Is.EqualTo(AnimationHash.Compute("idle")));
        }

        [Test]
        public void TryResolveState_MapsQuantizedHashToFullHash()
        {
            int walkHash = AnimationHash.Compute("walk");

            Assert.That(_bridge.TryResolveState((ushort)(walkHash & 0xFFFF), out int resolved), Is.True);
            Assert.That(resolved, Is.EqualTo(walkHash));
            Assert.That(_bridge.TryResolveState(0xFFFF, out _), Is.False);
        }

        private static AnimationStateMachineDef CreateMachine()
        {
            var machine = new AnimationStateMachineDef
            {
                Hash = AnimationHash.Compute("test.machine"),
                Name = "test",
                DefaultStateHash = AnimationHash.Compute("idle"),
            };
            machine.AddState(new AnimationStateDef
            {
                Hash = AnimationHash.Compute("idle"),
                Name = "idle",
                Duration = 1d,
                Loop = true,
            });
            machine.AddState(new AnimationStateDef
            {
                Hash = AnimationHash.Compute("walk"),
                Name = "walk",
                Duration = 1d,
                Loop = true,
            });
            return machine;
        }
    }
}
