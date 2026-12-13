using System;
using System.IO;
using HN.Framework.Core.Capability;
using NUnit.Framework;

namespace HN.FrameworkTest.Tests.Unit.PlatformAdapters
{
    /// <summary>
    /// IStorageProvider 运行时实现测试：内存存储的键值语义，文件存储的跨实例持久化与路径安全。
    /// </summary>
    [TestFixture]
    public class StorageTests
    {
        private string _rootDirectory;
        private MemoryStorageProvider _memory;

        [SetUp]
        public void SetUp()
        {
            _rootDirectory = Path.Combine(Path.GetTempPath(), "hn-storage-tests", Guid.NewGuid().ToString("N"));
            _memory = new MemoryStorageProvider();
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_rootDirectory))
            {
                Directory.Delete(_rootDirectory, true);
            }
        }

        [Test]
        public void Memory_SaveAndLoad_ReturnsStoredValue()
        {
            _memory.Save("quest", "progress-1");

            Assert.That(_memory.Load("quest"), Is.EqualTo("progress-1"));
        }

        [Test]
        public void Memory_SaveExistingKey_OverwritesValue()
        {
            _memory.Save("quest", "first");
            _memory.Save("quest", "second");

            Assert.That(_memory.Load("quest"), Is.EqualTo("second"));
        }

        [Test]
        public void Memory_LoadMissingKey_ReturnsNull()
        {
            Assert.That(_memory.Load("missing"), Is.Null);
        }

        [Test]
        public void Memory_Delete_RemovesValue()
        {
            _memory.Save("quest", "progress-1");

            _memory.Delete("quest");

            Assert.That(_memory.Load("quest"), Is.Null);
        }

        [Test]
        public void Memory_DeleteMissingKey_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => _memory.Delete("missing"));
        }

        [Test]
        public void Memory_SaveNullKey_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _memory.Save(null, "value"));
        }

        [Test]
        public void Memory_SaveEmptyKey_Throws()
        {
            Assert.Throws<ArgumentException>(() => _memory.Save(" ", "value"));
        }

        [Test]
        public void Memory_SaveNullValue_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _memory.Save("quest", null));
        }

        [Test]
        public void File_Constructor_CreatesRootDirectory()
        {
            var storage = new FileStorageProvider(_rootDirectory);

            Assert.That(Directory.Exists(storage.RootDirectory), Is.True);
        }

        [Test]
        public void File_Constructor_NullOrEmptyRoot_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new FileStorageProvider(null));
            Assert.Throws<ArgumentException>(() => new FileStorageProvider(" "));
        }

        [Test]
        public void File_SaveAndLoad_PersistsAcrossInstances()
        {
            var first = new FileStorageProvider(_rootDirectory);
            first.Save("quest", "progress-1");

            var second = new FileStorageProvider(_rootDirectory);

            Assert.That(second.Load("quest"), Is.EqualTo("progress-1"));
        }

        [Test]
        public void File_SaveExistingKey_OverwritesValue()
        {
            var storage = new FileStorageProvider(_rootDirectory);
            storage.Save("quest", "first");
            storage.Save("quest", "second");

            Assert.That(storage.Load("quest"), Is.EqualTo("second"));
        }

        [Test]
        public void File_LoadMissingKey_ReturnsNull()
        {
            var storage = new FileStorageProvider(_rootDirectory);

            Assert.That(storage.Load("missing"), Is.Null);
        }

        [Test]
        public void File_Delete_RemovesPersistedValue()
        {
            var storage = new FileStorageProvider(_rootDirectory);
            storage.Save("quest", "progress-1");

            storage.Delete("quest");

            var reopened = new FileStorageProvider(_rootDirectory);
            Assert.That(reopened.Load("quest"), Is.Null);
        }

        [Test]
        public void File_KeyWithPathSeparators_StaysInsideRoot()
        {
            var storage = new FileStorageProvider(_rootDirectory);

            storage.Save("../escape", "value-1");
            storage.Save("a/b", "value-2");

            Assert.That(storage.Load("../escape"), Is.EqualTo("value-1"));
            Assert.That(storage.Load("a/b"), Is.EqualTo("value-2"));
            Assert.That(Directory.GetDirectories(_rootDirectory), Is.Empty);
            Assert.That(Directory.GetFiles(_rootDirectory), Has.Length.EqualTo(2));
            Assert.That(File.Exists(Path.Combine(_rootDirectory, "..", "escape.dat")), Is.False);
        }
    }
}
