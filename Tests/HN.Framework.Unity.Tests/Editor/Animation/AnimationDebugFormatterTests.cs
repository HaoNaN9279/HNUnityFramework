using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Editor.Animation.Debug;
using NUnit.Framework;

namespace HN.Framework.Unity.Tests.Editor.Animation
{
    /// <summary>
    /// 动画调试文本格式化测试。
    /// </summary>
    [TestFixture]
    public class AnimationDebugFormatterTests
    {
        [Test]
        public void Describe_Null_ReturnsPlaceholder()
        {
            Assert.That(AnimationDebugFormatter.Describe(null), Is.EqualTo("<null>"));
        }

        [Test]
        public void Describe_ContainsStatePhaseAndLayer()
        {
            var idle = new AnimationStateDef
            {
                Hash = AnimationHash.Compute("idle"),
                Name = "idle",
                Duration = 1d,
            };

            var machine = new AnimationStateMachineDef
            {
                Hash = AnimationHash.Compute("debug.machine"),
                Name = "debug",
                DefaultStateHash = idle.Hash,
            };
            machine.AddState(idle);

            var instance = new AnimationLogicInstance(7);
            instance.SetDefinition(machine);
            instance.Tick(0.25);

            string text = AnimationDebugFormatter.Describe(instance);

            Assert.That(text, Does.Contain("Instance #"));
            Assert.That(text, Does.Contain("idle"));
            Assert.That(text, Does.Contain("Phase :"));
            Assert.That(text, Does.Contain("Layer 0"));
            Assert.That(text, Does.Contain("Transition :"));
        }
    }
}
