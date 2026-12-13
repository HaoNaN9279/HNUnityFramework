using System;
using System.Collections.Generic;
using System.Reflection;
using HN.Framework.Core.Level.Logic.AI;
using HN.Framework.Unity.Level.Logic.AI;
using NUnit.Framework;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Level.Logic.AI
{
    [TestFixture]
    public class AIAgentComponentTests
    {
        private GameObject m_GameObject;
        private AIAgentComponent m_Component;

        [SetUp]
        public void SetUp()
        {
            m_GameObject = new GameObject("TestAgent");
            m_GameObject.hideFlags = HideFlags.HideAndDontSave;
            m_Component = m_GameObject.AddComponent<AIAgentComponent>();
            m_Component.AutoActivate = false;
            InvokeAwake(m_Component);
            m_Component.Agent.Pipeline.SetLayer(PipelineLayer.Strategic, new StubStrategy());
        }

        [TearDown]
        public void TearDown()
        {
            if (m_GameObject != null)
            {
                UnityEngine.Object.DestroyImmediate(m_GameObject);
            }
        }

        [Test]
        public void Awake_InitializesAgent()
        {
            Assert.IsNotNull(m_Component.Agent);
            Assert.AreEqual(AgentStatus.Inactive, m_Component.Agent.Status);
        }

        [Test]
        public void Activate_SetsAgentActive()
        {
            m_Component.Activate();
            Assert.AreEqual(AgentStatus.Active, m_Component.Agent.Status);
        }

        [Test]
        public void Deactivate_SetsAgentInactive()
        {
            m_Component.Activate();
            m_Component.Deactivate();
            Assert.AreEqual(AgentStatus.Inactive, m_Component.Agent.Status);
        }

        [Test]
        public void PauseAndResume_WorkCorrectly()
        {
            m_Component.Activate();
            m_Component.Pause();
            Assert.AreEqual(AgentStatus.Paused, m_Component.Agent.Status);

            m_Component.Resume();
            Assert.AreEqual(AgentStatus.Active, m_Component.Agent.Status);
        }

        [Test]
        public void AutoActivate_AwakeActivatesAgent()
        {
            var go = new GameObject("TestAutoActivate");
            go.hideFlags = HideFlags.HideAndDontSave;
            var comp = go.AddComponent<AIAgentComponent>();
            comp.AutoActivate = true;
            comp.AutoActivateStrategy = new StubStrategy();
            InvokeAwake(comp);

            Assert.IsNotNull(comp.Agent);
            Assert.AreEqual(AgentStatus.Active, comp.Agent.Status);
            UnityEngine.Object.DestroyImmediate(go);
        }

        [Test]
        public void GetBlackboard_ReturnsAgentBlackboard()
        {
            Assert.IsNotNull(m_Component.GetBlackboard());
        }

        [Test]
        public void GetWorldState_ReturnsAgentWorldState()
        {
            Assert.IsNotNull(m_Component.GetWorldState());
        }

        [Test]
        public void GetPerception_ReturnsAgentPerception()
        {
            Assert.IsNotNull(m_Component.GetPerception());
        }

        // EditMode 下 AddComponent 不会触发未标 ExecuteInEditMode/ExecuteAlways 的 Awake，
        // 测试显式调用以覆盖组件在运行时被激活后的初始化逻辑。
        private static void InvokeAwake(AIAgentComponent component)
        {
            var method = typeof(AIAgentComponent).GetMethod(
                "Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "AIAgentComponent.Awake not found");
            method.Invoke(component, null);
        }

        private sealed class StubStrategy : IDecisionStrategy
        {
            public string Name => "Stub";

            public int Priority => 0;

            public bool IsEnabled { get; set; } = true;

            public void Initialize()
            {
            }

            public IReadOnlyList<IActionCommand> Evaluate(IEvaluationContext context)
            {
                return Array.Empty<IActionCommand>();
            }

            public void Reset()
            {
            }
        }
    }
}
