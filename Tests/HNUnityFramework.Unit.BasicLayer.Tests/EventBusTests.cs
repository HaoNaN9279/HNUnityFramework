using System;
using System.Collections.Generic;
using NUnit.Framework;
using HN.Framework.Core.Capability.Event;

namespace HN.FrameworkTest.Tests.Unit.BasicLayer
{
    /// <summary>
    /// EventBus 单元测试：订阅、取消、发布、异常隔离与并发安全。
    /// </summary>
    [TestFixture]
    public class EventBusTests
    {
        private sealed class Payload
        {
            public int Value;
        }

        private sealed class OtherPayload
        {
        }

        private EventBus _bus;

        [SetUp]
        public void SetUp()
        {
            _bus = new EventBus();
        }

        [Test]
        public void Subscribe_ThenPublish_InvokesHandler()
        {
            int received = 0;
            _bus.Subscribe<Payload>(p => received = p.Value);

            _bus.Publish(new Payload { Value = 7 });

            Assert.That(received, Is.EqualTo(7));
        }

        [Test]
        public void Publish_WithoutSubscribers_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => _bus.Publish(new Payload()));
        }

        [Test]
        public void Unsubscribe_StopsInvocation()
        {
            int count = 0;
            Action<Payload> handler = _ => count++;
            _bus.Subscribe(handler);
            _bus.Publish(new Payload());
            _bus.Unsubscribe(handler);
            _bus.Publish(new Payload());

            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void Subscribe_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _bus.Subscribe<Payload>(null));
        }

        [Test]
        public void Unsubscribe_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _bus.Unsubscribe<Payload>(null));
        }

        [Test]
        public void Publish_HandlerThrows_OtherHandlersStillRun()
        {
            int second = 0;
            _bus.Subscribe<Payload>(_ => throw new InvalidOperationException("boom"));
            _bus.Subscribe<Payload>(_ => second = 1);

            Assert.DoesNotThrow(() => _bus.Publish(new Payload()));
            Assert.That(second, Is.EqualTo(1));
        }

        [Test]
        public void HasSubscribers_ReflectsSubscriptionState()
        {
            Assert.That(_bus.HasSubscribers<Payload>(), Is.False);
            Action<Payload> handler = _ => { };
            _bus.Subscribe(handler);
            Assert.That(_bus.HasSubscribers<Payload>(), Is.True);
            _bus.Unsubscribe(handler);
            Assert.That(_bus.HasSubscribers<Payload>(), Is.False);
        }

        [Test]
        public void Publish_OnlyNotifiesMatchingEventType()
        {
            int payloadCount = 0;
            int otherCount = 0;
            _bus.Subscribe<Payload>(_ => payloadCount++);
            _bus.Subscribe<OtherPayload>(_ => otherCount++);

            _bus.Publish(new Payload());

            Assert.That(payloadCount, Is.EqualTo(1));
            Assert.That(otherCount, Is.EqualTo(0));
        }

        [Test]
        public void Publish_MultipleHandlers_AllInvoked()
        {
            int total = 0;
            _bus.Subscribe<Payload>(_ => total++);
            _bus.Subscribe<Payload>(_ => total++);

            _bus.Publish(new Payload());

            Assert.That(total, Is.EqualTo(2));
        }

        [Test]
        public void Publish_DuringCallback_DoesNotInvokeNewSubscriberInSamePublish()
        {
            int addedCount = 0;
            Action<Payload> added = _ => addedCount++;
            _bus.Subscribe<Payload>(_ => _bus.Subscribe(added));

            _bus.Publish(new Payload());

            Assert.That(addedCount, Is.EqualTo(0));
        }

        [Test]
        public void SubscribeAndPublish_FromMultipleThreads_DoesNotThrow()
        {
            var exceptions = new List<Exception>();
            var threads = new List<System.Threading.Thread>();
            for (int i = 0; i < 4; i++)
            {
                var thread = new System.Threading.Thread(() =>
                {
                    try
                    {
                        for (int n = 0; n < 200; n++)
                        {
                            Action<Payload> handler = _ => { };
                            _bus.Subscribe(handler);
                            _bus.Publish(new Payload());
                            _bus.Unsubscribe(handler);
                        }
                    }
                    catch (Exception ex)
                    {
                        exceptions.Add(ex);
                    }
                });
                threads.Add(thread);
                thread.Start();
            }

            foreach (var thread in threads)
            {
                thread.Join();
            }

            Assert.That(exceptions, Is.Empty);
        }
    }
}
