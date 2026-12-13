using HN.Framework.Core.Capability.Network.Messages;
using HN.Framework.Unity.Capability.Network;
using NUnit.Framework;

namespace HN.Framework.Unity.Tests.Capability.Network
{
    /// <summary>
    /// 验证 FishNetMessageBus 在场景无 NetworkManager 时的降级行为。
    /// </summary>
    [TestFixture]
    public class FishNetMessageBusTests
    {
        [Test]
        public void RegisterHandler_NoNetworkManager_DoesNotThrow()
        {
            var bus = new FishNetMessageBus();

            Assert.DoesNotThrow(() => bus.RegisterHandler<FrameDataMessage>(message => { }));
        }

        [Test]
        public void Dispose_NoNetworkManager_DoesNotThrow()
        {
            var bus = new FishNetMessageBus();
            bus.RegisterHandler<FrameDataMessage>(message => { });

            Assert.DoesNotThrow(() => bus.Dispose());
        }
    }
}
