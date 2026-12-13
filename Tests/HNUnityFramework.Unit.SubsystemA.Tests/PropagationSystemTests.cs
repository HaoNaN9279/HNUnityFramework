using System;
using System.Collections.Generic;
using FixedMathSharp;
using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Combat;

namespace HN.FrameworkTest.Tests.Unit.SubsystemA
{
    /// <summary>
    /// 传播系统测试：跳数、过滤、去重、命中效果与事件。
    /// </summary>
    [TestFixture]
    public class PropagationSystemTests
    {
        private Dictionary<int, AttributeSet<int>> _targetAttributes;
        private EffectPipeline<int> _effects;
        private PropagationSystem<int> _propagation;
        private AttributeType _hp;

        [SetUp]
        public void SetUp()
        {
            var definitions = new List<AttributeDefinition>
            {
                new AttributeDefinition { Id = 1, Name = "HP", InitialValue = (Fixed64)100 },
            };
            var manager = new AttributeTypeManager();
            manager.LoadFromDefinitions(definitions);
            _hp = manager.GetType("HP");

            _targetAttributes = new Dictionary<int, AttributeSet<int>>();
            _effects = new EffectPipeline<int>();
            _propagation = new PropagationSystem<int>(id =>
            {
                if (!_targetAttributes.TryGetValue(id, out var set))
                {
                    set = new AttributeSet<int>();
                    set.InitializeFromDefinitions(definitions);
                    _targetAttributes[id] = set;
                }
                return set;
            });
        }

        private static PropagationSpec<int> CreateSpec(int maxHops, bool withEffect = false, Fixed64? decay = null)
        {
            var spec = new PropagationSpec<int>
            {
                PropagationId = 1,
                MaxHops = maxHops,
                IntensityDecay = decay ?? Fixed64.One,
            };
            if (withEffect)
            {
                spec.OnHitEffects.Add(new EffectSpec<int>
                {
                    EffectId = 1,
                    Type = EffectType.Duration,
                    Duration = (Fixed64)10,
                    AttributeModifiers = new List<AttributeModifier<int>>
                    {
                        new AttributeModifier<int>(HP(), new Modifier<int>(1, ModifierOp.Add, (Fixed64)5, 0)),
                    },
                });
            }
            return spec;
        }

        private static AttributeType HP()
        {
            var manager = new AttributeTypeManager();
            manager.LoadFromDefinitions(new List<AttributeDefinition>
            {
                new AttributeDefinition { Id = 1, Name = "HP", InitialValue = (Fixed64)0 },
            });
            return manager.GetType("HP");
        }

        private sealed class ScriptedStrategy : IPropagationStrategy<int>
        {
            private readonly Queue<int[]> _hops;

            public ScriptedStrategy(params int[][] hops)
            {
                _hops = new Queue<int[]>(hops);
            }

            public void FindTargets(PropagationContext<int> context, List<int> results)
            {
                if (_hops.Count == 0) return;
                results.AddRange(_hops.Dequeue());
            }
        }

        private sealed class BlockingFilter : IPropagationFilter<int>
        {
            public int Blocked { get; set; }

            public bool Pass(int target, PropagationContext<int> context) => target != Blocked;
        }

        [Test]
        public void Propagate_NullSpec_Throws()
        {
            Assert.Throws<ArgumentNullException>(
                () => _propagation.Propagate(null, new ScriptedStrategy(), null, 0, null, _effects, null));
        }

        [Test]
        public void Propagate_NullStrategy_Throws()
        {
            Assert.Throws<ArgumentNullException>(
                () => _propagation.Propagate(CreateSpec(1), null, null, 0, null, _effects, null));
        }

        [Test]
        public void Propagate_ZeroMaxHops_ReturnsEmpty()
        {
            var result = _propagation.Propagate(CreateSpec(0), new ScriptedStrategy(new[] { 2 }), null, 0, null, _effects, null);

            Assert.That(result.Success, Is.False);
            Assert.That(result.HitEntities, Is.Empty);
        }

        [Test]
        public void Propagate_HitsTargetsUpToMaxHops()
        {
            var result = _propagation.Propagate(
                CreateSpec(2),
                new ScriptedStrategy(new[] { 2 }, new[] { 3 }, new[] { 4 }),
                null, 0, null, _effects, null);

            Assert.That(result.Success, Is.True);
            Assert.That(result.HitEntities, Is.EqualTo(new[] { 2, 3 }));
            Assert.That(result.TotalHops, Is.EqualTo(2));
        }

        [Test]
        public void Propagate_FilterRejectsTarget()
        {
            var result = _propagation.Propagate(
                CreateSpec(1),
                new ScriptedStrategy(new[] { 2, 3 }),
                new BlockingFilter { Blocked = 2 }, 0, null, _effects, null);

            Assert.That(result.HitEntities, Is.EqualTo(new[] { 3 }));
        }

        [Test]
        public void Propagate_RepeatedTargetOnly_StopsPropagation()
        {
            var result = _propagation.Propagate(
                CreateSpec(3),
                new ScriptedStrategy(new[] { 2 }, new[] { 2 }, new[] { 3 }),
                null, 0, null, _effects, null);

            // 第 2 跳候选全部已命中 → 提前结束，第 3 跳不再执行。
            Assert.That(result.HitEntities, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void Propagate_AppliesOnHitEffectsToTargetAttributes()
        {
            var hp = HP();
            var result = _propagation.Propagate(
                CreateSpec(1, withEffect: true),
                new ScriptedStrategy(new[] { 7 }),
                null, 0, null, _effects, null);

            Assert.That(result.HitEntities, Is.EqualTo(new[] { 7 }));
            Assert.That(_targetAttributes[7].GetFinalValue(hp), Is.EqualTo((Fixed64)105));
        }

        [Test]
        public void Propagate_FiresStartedAndCompleteEvents()
        {
            bool started = false;
            bool completed = false;
            _propagation.OnPropagationStarted += _ => started = true;
            _propagation.OnPropagationComplete += (_, _) => completed = true;

            _propagation.Propagate(CreateSpec(1), new ScriptedStrategy(new[] { 2 }), null, 0, null, _effects, null);

            Assert.That(started, Is.True);
            Assert.That(completed, Is.True);
        }

        [Test]
        public void Propagate_IntensityMultiplierDecaysPerHop()
        {
            Fixed64 observed = Fixed64.Zero;
            _propagation.OnTargetHit += context => { if (context.HitEntities.Count == 2) observed = context.IntensityMultiplier; };

            _propagation.Propagate(
                CreateSpec(3, decay: (Fixed64)0.5m),
                new ScriptedStrategy(new[] { 2 }, new[] { 3 }),
                null, 0, null, _effects, null);

            Assert.That(observed, Is.EqualTo((Fixed64)0.5m));
        }

        [Test]
        public void Propagate_NoCandidates_StopsEarly()
        {
            var result = _propagation.Propagate(
                CreateSpec(3), new ScriptedStrategy(new[] { 2 }), null, 0, null, _effects, null);

            // 空第二跳仍计一次尝试，按现状断言。
            Assert.That(result.TotalHops, Is.EqualTo(2));
            Assert.That(result.HitEntities, Is.EqualTo(new[] { 2 }));
        }
    }
}
