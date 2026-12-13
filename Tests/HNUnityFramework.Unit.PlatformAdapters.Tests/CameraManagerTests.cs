using System;
using System.Collections.Generic;
using Cinemachine;
using NUnit.Framework;
using UnityEngine;
using HN.Framework.Core.Capability.Camera;
using HN.Framework.Unity.Capability.Camera;

namespace HN.FrameworkTest.Tests.Unit.PlatformAdapters
{
    /// <summary>
    /// CameraManager/CameraHandle 测试：虚拟摄像机注册、预设、切换优先级、振动降级与释放。
    /// </summary>
    [TestFixture]
    public class CameraManagerTests
    {
        private CameraManager _manager;
        private readonly List<GameObject> _objects = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _manager = new CameraManager();
        }

        [TearDown]
        public void TearDown()
        {
            _manager.Dispose();
            foreach (GameObject go in _objects)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            _objects.Clear();
        }

        private CinemachineVirtualCamera CreateVirtualCamera(string name)
        {
            var go = new GameObject(name);
            go.hideFlags = HideFlags.HideAndDontSave;
            _objects.Add(go);
            return go.AddComponent<CinemachineVirtualCamera>();
        }

        private static CameraPreset CreatePreset(string name, float fov, int priority)
        {
            return new CameraPreset(name)
            {
                FieldOfView = fov,
                Priority = priority,
                NearClipPlane = 0.1f,
                FarClipPlane = 500f,
            };
        }

        [Test]
        public void RegisterCamera_ReturnsHandleWithName()
        {
            CameraHandle handle = _manager.RegisterCamera("Main", CreateVirtualCamera("Main"));

            Assert.That(handle.Name, Is.EqualTo("Main"));
            Assert.That(_manager.GetCamera("Main"), Is.SameAs(handle));
        }

        [Test]
        public void GetCamera_Unknown_ReturnsNull()
        {
            Assert.That(_manager.GetCamera("Missing"), Is.Null);
        }

        [Test]
        public void RegisterCamera_SameName_ReplacesHandle()
        {
            _manager.RegisterCamera("Main", CreateVirtualCamera("Main1"));
            CameraHandle second = _manager.RegisterCamera("Main", CreateVirtualCamera("Main2"));

            Assert.That(_manager.GetCamera("Main"), Is.SameAs(second));
        }

        [Test]
        public void RegisterPreset_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _manager.RegisterPreset(null));
        }

        [Test]
        public void RegisterPreset_BeforeCamera_AppliedOnRegister()
        {
            _manager.RegisterPreset(CreatePreset("Main", 45f, 15));
            CinemachineVirtualCamera vcam = CreateVirtualCamera("Main");

            _manager.RegisterCamera("Main", vcam);

            Assert.That(vcam.Priority, Is.EqualTo(15));
            Assert.That(vcam.m_Lens.FieldOfView, Is.EqualTo(45f));
        }

        [Test]
        public void RegisterPreset_AfterCamera_AppliedImmediately()
        {
            CinemachineVirtualCamera vcam = CreateVirtualCamera("Main");
            _manager.RegisterCamera("Main", vcam);

            _manager.RegisterPreset(CreatePreset("Main", 30f, 25));

            Assert.That(vcam.Priority, Is.EqualTo(25));
            Assert.That(vcam.m_Lens.FieldOfView, Is.EqualTo(30f));
        }

        [Test]
        public void TryGetPreset_And_RemovePreset()
        {
            _manager.RegisterPreset(CreatePreset("Main", 45f, 15));

            Assert.That(_manager.TryGetPreset("Main", out CameraPreset preset), Is.True);
            Assert.That(preset.FieldOfView, Is.EqualTo(45f));

            _manager.RemovePreset("Main");
            Assert.That(_manager.TryGetPreset("Main", out _), Is.False);
        }

        [Test]
        public void SetActiveCamera_TargetGetsHighPriorityOthersDefault()
        {
            CinemachineVirtualCamera a = CreateVirtualCamera("A");
            CinemachineVirtualCamera b = CreateVirtualCamera("B");
            _manager.RegisterCamera("A", a);
            _manager.RegisterCamera("B", b);

            _manager.SetActiveCamera("B");

            Assert.That(b.Priority, Is.EqualTo(20));
            Assert.That(a.Priority, Is.EqualTo(10));
        }

        [Test]
        public void SetActiveCamera_Unknown_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => _manager.SetActiveCamera("Missing"));
        }

        [Test]
        public void BlendToCamera_TargetGetsHighPriority()
        {
            CinemachineVirtualCamera a = CreateVirtualCamera("A");
            CinemachineVirtualCamera b = CreateVirtualCamera("B");
            _manager.RegisterCamera("A", a);
            _manager.RegisterCamera("B", b);

            _manager.BlendToCamera("B", 0.5f);

            Assert.That(b.Priority, Is.EqualTo(20));
            Assert.That(a.Priority, Is.EqualTo(10));
        }

        [Test]
        public void BlendToCamera_Unknown_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => _manager.BlendToCamera("Missing", 0.5f));
        }

        [Test]
        public void GetActiveCamera_WithoutBrain_ReturnsNull()
        {
            _manager.RegisterCamera("Main", CreateVirtualCamera("Main"));

            Assert.That(_manager.GetActiveCamera(), Is.Null);
        }

        [Test]
        public void Shake_WithoutBrain_DoesNotThrow()
        {
            _manager.RegisterCamera("Main", CreateVirtualCamera("Main"));
            var profile = new CameraShakeProfile { Duration = 0.2f };

            Assert.DoesNotThrow(() => _manager.Shake("Main", profile));
            Assert.DoesNotThrow(() => _manager.StopShake("Main"));
        }

        [Test]
        public void Shake_NullProfile_DoesNotThrow()
        {
            _manager.RegisterCamera("Main", CreateVirtualCamera("Main"));

            Assert.DoesNotThrow(() => _manager.Shake("Main", null));
        }

        [Test]
        public void Handle_SetFollowAndLookAt()
        {
            CinemachineVirtualCamera vcam = CreateVirtualCamera("Main");
            CameraHandle handle = _manager.RegisterCamera("Main", vcam);
            var target = new GameObject("Target");
            target.hideFlags = HideFlags.HideAndDontSave;
            _objects.Add(target);

            handle.SetFollow(target.transform);
            handle.SetLookAt(target.transform);

            Assert.That(vcam.Follow, Is.EqualTo(target.transform));
            Assert.That(vcam.LookAt, Is.EqualTo(target.transform));
        }

        [Test]
        public void Dispose_ClearsRegisteredCameras()
        {
            _manager.RegisterCamera("Main", CreateVirtualCamera("Main"));

            _manager.Dispose();

            Assert.That(_manager.GetCamera("Main"), Is.Null);
            Assert.That(_manager.GetActiveCamera(), Is.Null);
        }
    }
}
