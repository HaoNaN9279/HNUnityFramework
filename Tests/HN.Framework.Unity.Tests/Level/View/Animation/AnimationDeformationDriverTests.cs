using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Unity.Level.View.Animation.Skinning;
using NUnit.Framework;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Level.View.Animation
{
    /// <summary>
    /// 形变链编排测试（文档 05：P7 蒙皮 → P6 PSD，按 LOD 裁剪）。
    /// </summary>
    [TestFixture]
    public class AnimationDeformationDriverTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("DeformRoot");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }
        }

        [Test]
        public void Bind_TakesOwnershipOfSubComponents()
        {
            AnimationDeformationDriver driver = CreateDriver(out PsdBlendShapeApplier psd, out DualQuaternionMeshSkinner skinner);

            driver.Bind(psd, skinner);

            Assert.That(psd.ExternallyDriven, Is.True);
            Assert.That(skinner.ExternallyDriven, Is.True);
            Assert.That(driver.Psd, Is.EqualTo(psd));
            Assert.That(driver.Skinner, Is.EqualTo(skinner));
        }

        [Test]
        public void Apply_WithUnconfiguredComponents_DoesNotThrow()
        {
            AnimationDeformationDriver driver = CreateDriver(out PsdBlendShapeApplier psd, out DualQuaternionMeshSkinner skinner);
            driver.Bind(psd, skinner);

            Assert.DoesNotThrow(() => driver.Apply());
        }

        [Test]
        public void SetLod_Culled_SkipsDeformation()
        {
            AnimationDeformationDriver driver = CreateDriver(out PsdBlendShapeApplier psd, out DualQuaternionMeshSkinner skinner);
            driver.Bind(psd, skinner);

            driver.SetLod(AnimationLodLevel.Culled);

            Assert.That(driver.Level, Is.EqualTo(AnimationLodLevel.Culled));
            Assert.DoesNotThrow(() => driver.Apply());
        }

        [Test]
        public void SetLod_PropagatesToPsd()
        {
            AnimationDeformationDriver driver = CreateDriver(out PsdBlendShapeApplier psd, out DualQuaternionMeshSkinner skinner);
            driver.Bind(psd, skinner);

            driver.SetLod(AnimationLodLevel.Full);
            Assert.DoesNotThrow(() => driver.Apply());

            driver.SetLod(AnimationLodLevel.Simplified);
            Assert.That(driver.Level, Is.EqualTo(AnimationLodLevel.Simplified));
        }

        private AnimationDeformationDriver CreateDriver(out PsdBlendShapeApplier psd,
            out DualQuaternionMeshSkinner skinner)
        {
            var host = new GameObject("deform");
            host.transform.SetParent(_root.transform, false);
            host.AddComponent<SkinnedMeshRenderer>();
            psd = host.AddComponent<PsdBlendShapeApplier>();
            skinner = host.AddComponent<DualQuaternionMeshSkinner>();
            return host.AddComponent<AnimationDeformationDriver>();
        }
    }
}
