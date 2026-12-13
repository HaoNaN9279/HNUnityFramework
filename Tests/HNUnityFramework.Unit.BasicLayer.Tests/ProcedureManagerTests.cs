using System;
using NUnit.Framework;
using HN.Framework.Core.Capability;

namespace HN.FrameworkTest.Tests.Unit.BasicLayer
{
    /// <summary>
    /// ProcedureManager 单元测试：状态注册、启动、切换、移除与事件派发。
    /// </summary>
    [TestFixture]
    public class ProcedureManagerTests
    {
        private sealed class TestProcedureState : ProcedureState
        {
            public int EnterCount;
            public int ExitCount;
            public int TickCount;
            public int LateTickCount;

            public override void Initialize(string name)
            {
                base.Initialize(name);
                EnterCount = 0;
                ExitCount = 0;
                TickCount = 0;
                LateTickCount = 0;
                EnterEvent += () => EnterCount++;
                ExitEvent += () => ExitCount++;
                TickEvent += () => TickCount++;
                LateTickEvent += () => LateTickCount++;
            }
        }

        private ProcedureManager _manager;

        [SetUp]
        public void SetUp()
        {
            _manager = new ProcedureManager();
        }

        [Test]
        public void AddState_AssignsName()
        {
            TestProcedureState state = _manager.AddState<TestProcedureState>("Boot");

            Assert.That(state.Name, Is.EqualTo("Boot"));
        }

        [Test]
        public void AddState_DuplicateName_Throws()
        {
            _manager.AddState<TestProcedureState>("Boot");

            Assert.Throws<InvalidOperationException>(() => _manager.AddState<TestProcedureState>("Boot"));
        }

        [Test]
        public void Start_UnknownState_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => _manager.Start("Missing"));
        }

        [Test]
        public void Start_EntersState()
        {
            TestProcedureState state = _manager.AddState<TestProcedureState>("Boot");

            _manager.Start("Boot");

            Assert.That(state.EnterCount, Is.EqualTo(1));
            Assert.That(_manager.CurrentStateName, Is.EqualTo("Boot"));
        }

        [Test]
        public void ChangeState_ExitsCurrentAndEntersTarget()
        {
            TestProcedureState boot = _manager.AddState<TestProcedureState>("Boot");
            TestProcedureState menu = _manager.AddState<TestProcedureState>("Menu");
            _manager.Start("Boot");

            _manager.ChangeState("Menu");

            Assert.That(boot.ExitCount, Is.EqualTo(1));
            Assert.That(menu.EnterCount, Is.EqualTo(1));
            Assert.That(_manager.CurrentStateName, Is.EqualTo("Menu"));
        }

        [Test]
        public void ChangeState_SameState_DoesNotFireEvents()
        {
            TestProcedureState boot = _manager.AddState<TestProcedureState>("Boot");
            _manager.Start("Boot");

            _manager.ChangeState("Boot");

            Assert.That(boot.EnterCount, Is.EqualTo(1));
            Assert.That(boot.ExitCount, Is.EqualTo(0));
        }

        [Test]
        public void ChangeState_UnknownTarget_Throws()
        {
            _manager.AddState<TestProcedureState>("Boot");
            _manager.Start("Boot");

            Assert.Throws<InvalidOperationException>(() => _manager.ChangeState("Missing"));
        }

        [Test]
        public void ChangeState_BeforeStart_Throws()
        {
            _manager.AddState<TestProcedureState>("Boot");
            _manager.AddState<TestProcedureState>("Menu");

            Assert.Throws<InvalidOperationException>(() => _manager.ChangeState("Menu"));
        }

        [Test]
        public void RemoveState_Unknown_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => _manager.RemoveState("Missing"));
        }

        [Test]
        public void Shutdown_ExitsCurrentState()
        {
            TestProcedureState boot = _manager.AddState<TestProcedureState>("Boot");
            _manager.Start("Boot");

            _manager.Shutdown();

            Assert.That(boot.ExitCount, Is.EqualTo(1));
            Assert.That(_manager.CurrentStateName, Is.Null);
        }

        [Test]
        public void ClearAll_RemovesAllStates()
        {
            _manager.AddState<TestProcedureState>("Boot");
            _manager.AddState<TestProcedureState>("Menu");

            _manager.ClearAll();

            Assert.Throws<InvalidOperationException>(() => _manager.Start("Boot"));
        }

        [Test]
        public void TickAndLateTick_ForwardToCurrentState()
        {
            TestProcedureState boot = _manager.AddState<TestProcedureState>("Boot");
            _manager.Start("Boot");

            _manager.Tick();
            _manager.LateTick();

            Assert.That(boot.TickCount, Is.EqualTo(1));
            Assert.That(boot.LateTickCount, Is.EqualTo(1));
        }

        [Test]
        public void Tick_WithoutCurrentState_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => _manager.Tick());
            Assert.DoesNotThrow(() => _manager.LateTick());
        }
    }
}
