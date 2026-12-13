using System;
using System.Collections.Generic;
using NUnit.Framework;
using HN.Framework.Core.Capability.Debug;
using HN.Framework.Core.Driver.Common.Debug;

namespace HN.FrameworkTest.Tests.Unit.BasicLayer
{
    /// <summary>
    /// DebugCommandRegistry 查询层测试：精确查找、前缀搜索与参数校验。
    /// </summary>
    [TestFixture]
    public class DebugRegistryTests
    {
        private sealed class FakeCommand : IDebugCommand
        {
            public FakeCommand(string name)
            {
                Name = name;
            }

            public string Name { get; }

            public string Description => Name;

            public void Execute(string[] args)
            {
            }
        }

        private DebugCommandRegistry _registry;

        [SetUp]
        public void SetUp()
        {
            var commands = new Dictionary<string, IDebugCommand>
            {
                ["pool.show"] = new FakeCommand("pool.show"),
                ["pool.clear"] = new FakeCommand("pool.clear"),
                ["pool"] = new FakeCommand("pool"),
                ["quest.show"] = new FakeCommand("quest.show"),
            };
            _registry = new DebugCommandRegistry(commands);
        }

        [Test]
        public void Count_ReturnsDictionaryCount()
        {
            Assert.That(_registry.Count, Is.EqualTo(4));
        }

        [Test]
        public void Find_KnownName_ReturnsCommand()
        {
            Assert.That(_registry.Find("quest.show").Name, Is.EqualTo("quest.show"));
        }

        [Test]
        public void Find_UnknownName_ReturnsNull()
        {
            Assert.That(_registry.Find("missing"), Is.Null);
        }

        [Test]
        public void Find_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _registry.Find(null));
        }

        [Test]
        public void Search_Prefix_MatchesIgnoringCase()
        {
            IReadOnlyList<IDebugCommand> result = _registry.Search("POOL.");

            Assert.That(result.Count, Is.EqualTo(2));
        }

        [Test]
        public void Search_EmptyPrefix_ReturnsAll()
        {
            Assert.That(_registry.Search(string.Empty).Count, Is.EqualTo(4));
        }

        [Test]
        public void Search_NoMatch_ReturnsEmpty()
        {
            Assert.That(_registry.Search("audio"), Is.Empty);
        }

        [Test]
        public void Search_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _registry.Search(null));
        }

        [Test]
        public void Constructor_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new DebugCommandRegistry(null));
        }
    }
}
