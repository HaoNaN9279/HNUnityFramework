#nullable enable

using System;
using System.Reflection;
using FishNet.Managing;
using FishNet.Managing.Server;
using FishNet.Managing.Timing;
using HN.Framework.Unity.Capability.Network;
using NUnit.Framework;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Capability.Network
{
    /// <summary>
    /// FishNetNetworkManager 的 EditMode 测试。验证包装器对 FishNet.NetworkManager 的适配行为。
    /// </summary>
    [TestFixture]
    public class FishNetNetworkManagerTests
    {
        private GameObject? _gameObject;
        private NetworkManager? _fishNetManager;
        private FishNetNetworkManager? _wrapper;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("FishNetNetworkManagerTest")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            _fishNetManager = _gameObject.AddComponent<NetworkManager>();
            _wrapper = new FishNetNetworkManager();
        }

        [TearDown]
        public void TearDown()
        {
            _wrapper = null;

            if (_gameObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_gameObject);
                _gameObject = null;
            }

            _fishNetManager = null;
        }

        #region Initialize

        /// <summary>
        /// 正常调用 Initialize 后，IsServer/IsClient/IsHost 不抛出异常。
        /// </summary>
        [Test]
        public void Initialize_SetsFishNetManager()
        {
            Assert.That(() => _wrapper!.Initialize(_fishNetManager!), Throws.Nothing);

            Assert.That(_wrapper!.IsServer, Is.False,
                "Should not be server after initialization without starting.");
            Assert.That(_wrapper.IsClient, Is.False,
                "Should not be client after initialization without starting.");
            Assert.That(_wrapper.IsHost, Is.False,
                "Should not be host after initialization without starting.");
        }

        /// <summary>
        /// 传入 null 时应抛出 ArgumentNullException。
        /// </summary>
        [Test]
        public void Initialize_Null_ThrowsArgumentNullException()
        {
            Assert.That(
                () => _wrapper!.Initialize(null!),
                Throws.ArgumentNullException);
        }

        #endregion

        #region Properties (Not Initialized)

        /// <summary>
        /// 未初始化时 IsServer 返回 false。
        /// </summary>
        [Test]
        public void IsServer_NotInitialized_ReturnsFalse()
        {
            Assert.That(_wrapper!.IsServer, Is.False);
        }

        /// <summary>
        /// 未初始化时 IsClient 返回 false。
        /// </summary>
        [Test]
        public void IsClient_NotInitialized_ReturnsFalse()
        {
            Assert.That(_wrapper!.IsClient, Is.False);
        }

        /// <summary>
        /// 未初始化时 IsHost 返回 false。
        /// </summary>
        [Test]
        public void IsHost_NotInitialized_ReturnsFalse()
        {
            Assert.That(_wrapper!.IsHost, Is.False);
        }

        #endregion

        #region GetNetworkTickInfo

        /// <summary>
        /// 网络未启动时 GetNetworkTickInfo 返回 (0, 0, 0)。
        /// </summary>
        [Test]
        public void GetNetworkTickInfo_NotStarted_ReturnsDefaults()
        {
            _wrapper!.Initialize(_fishNetManager!);

            // EditMode 下 NetworkManager.Awake 不会执行，子管理器不会自动创建；
            // 手动挂载并注入，覆盖「时序组件已就绪但服务端/客户端均未启动」的真实运行场景。
            var timeManager = _gameObject!.GetComponent<TimeManager>() ?? _gameObject.AddComponent<TimeManager>();
            var serverManager = _gameObject.GetComponent<ServerManager>() ?? _gameObject.AddComponent<ServerManager>();
            SetPrivateProperty(_fishNetManager!, "TimeManager", timeManager);
            SetPrivateProperty(_fishNetManager!, "ServerManager", serverManager);

            var info = _wrapper.GetNetworkTickInfo();

            Assert.That(info.tick, Is.EqualTo(0u),
                "Tick should be 0 when network is not started.");
            Assert.That(info.rtt, Is.EqualTo(0L),
                "Round trip time should be 0 when network is not started.");
            Assert.That(info.tickRate, Is.EqualTo(0),
                "Tick rate should be 0 when network is not started.");
        }

        /// <summary>
        /// 通过反射写入 FishNet 的私有 setter，模拟其初始化流程在 EditMode 下未执行的部分。
        /// </summary>
        private static void SetPrivateProperty(object target, string propertyName, object value)
        {
            var property = target.GetType().GetProperty(
                propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(property, Is.Not.Null, $"Property '{propertyName}' should exist.");
            property!.SetValue(target, value);
        }

        #endregion
    }
}
