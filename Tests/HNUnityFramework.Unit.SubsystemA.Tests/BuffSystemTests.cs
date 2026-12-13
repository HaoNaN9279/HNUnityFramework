using System;
using System.Collections.Generic;
using FixedMathSharp;
using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Combat;

namespace HN.FrameworkTest.Tests.Unit.SubsystemA
{
    /// <summary>
    /// Buff 系统测试：四种叠层规则、到期移除与事件。
    /// </summary>
    [TestFixture]
    public class BuffSystemTests
    {
        private AttributeSet<int> _attributes;
        private AttributeType _hp;
        private AttributeType _atk;
        private EffectPipeline<int> _effects;
        private BuffSystem<int> _buffs;

        [SetUp]
        public void SetUp()
        {
            var definitions = new List<AttributeDefinition>
            {
                new AttributeDefinition { Id = 1, Name = "HP", InitialValue = (Fixed64)100 },
                new AttributeDefinition { Id = 2, Name = "Attack", InitialValue = (Fixed64)10 },
            };
            var manager = new AttributeTypeManager();
            manager.LoadFromDefinitions(definitions);
            _hp = manager.GetType("HP");
            _atk = manager.GetType("Attack");

            _attributes = new AttributeSet<int>();
            _attributes.InitializeFromDefinitions(definitions);
            _effects = new EffectPipeline<int>();
            _buffs = new BuffSystem<int>();
        }

        private BuffSpec<int> CreateSpec(BuffStackRule rule = BuffStackRule.Single, Fixed64 duration = default)
        {
            return new BuffSpec<int>
            {
                BuffId = 1,
                Duration = duration,
                StackRule = rule,
                MaxStacks = 3,
                ApplyEffects = new List<EffectSpec<int>>
                {
                    new EffectSpec<int>
                    {
                        EffectId = 1,
                        Type = EffectType.Duration,
                        Duration = (Fixed64)100,
                        AttributeModifiers = new List<AttributeModifier<int>>
                        {
                            new AttributeModifier<int>(_hp, new Modifier<int>(1, ModifierOp.Add, (Fixed64)25, 0)),
                        },
                    },
                },
            };
        }

        private BuffSpec<int> CreateAttackSpec(Fixed64 duration = default, BuffStackRule rule = BuffStackRule.Single)
        {
            return new BuffSpec<int>
            {
                BuffId = 2,
                Duration = duration,
                StackRule = rule,
                MaxStacks = 3,
                ApplyEffects = new List<EffectSpec<int>>
                {
                    new EffectSpec<int>
                    {
                        EffectId = 2,
                        Type = EffectType.Duration,
                        Duration = (Fixed64)100,
                        AttributeModifiers = new List<AttributeModifier<int>>
                        {
                            new AttributeModifier<int>(_atk, new Modifier<int>(2, ModifierOp.Add, (Fixed64)10, 0)),
                        },
                    },
                },
            };
        }

        [Test]
        public void ApplyBuff_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _buffs.ApplyBuff(null, 0, 1, _attributes, _effects));
        }

        [Test]
        public void ApplyBuff_AddsActiveAndFiresApplied()
        {
            int? stacks = null;
            _buffs.OnBuffApplied += (_, _, _, s) => stacks = s;

            _buffs.ApplyBuff(CreateSpec(), 0, 1, _attributes, _effects);

            Assert.That(_buffs.ActiveCount, Is.EqualTo(1));
            Assert.That(stacks, Is.EqualTo(1));
            Assert.That(_attributes.GetFinalValue(_hp), Is.EqualTo((Fixed64)125));
        }

        [Test]
        public void ApplyBuff_Single_ReplacesExisting()
        {
            _buffs.ApplyBuff(CreateSpec(), 0, 1, _attributes, _effects);

            bool? natural = null;
            _buffs.OnBuffRemoved += (_, _, _, _, isNatural) => natural = isNatural;
            _buffs.ApplyBuff(CreateSpec(), 0, 1, _attributes, _effects);

            Assert.That(_buffs.ActiveCount, Is.EqualTo(1));
            Assert.That(natural, Is.False);
        }

        [Test]
        public void ApplyBuff_Multi_StacksUpToMax()
        {
            var spec = CreateSpec(BuffStackRule.Multi);
            int? oldStacks = null;
            int? newStacks = null;
            _buffs.OnBuffStackChanged += (_, _, _, o, n) => { oldStacks = o; newStacks = n; };

            _buffs.ApplyBuff(spec, 0, 1, _attributes, _effects);
            _buffs.ApplyBuff(spec, 0, 1, _attributes, _effects);

            Assert.That(_buffs.ActiveCount, Is.EqualTo(1));
            Assert.That(oldStacks, Is.EqualTo(1));
            Assert.That(newStacks, Is.EqualTo(2));
        }

        [Test]
        public void ApplyBuff_Multi_AtMaxStacks_IsIgnored()
        {
            var spec = CreateSpec(BuffStackRule.Multi);
            _buffs.ApplyBuff(spec, 0, 1, _attributes, _effects);
            _buffs.ApplyBuff(spec, 0, 1, _attributes, _effects);
            _buffs.ApplyBuff(spec, 0, 1, _attributes, _effects);

            int fired = 0;
            _buffs.OnBuffStackChanged += (_, _, _, _, _) => fired++;
            _buffs.ApplyBuff(spec, 0, 1, _attributes, _effects);

            Assert.That(fired, Is.EqualTo(0));
            Assert.That(_buffs.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void Tick_ExpiresBuffAndFiresNaturalRemoval()
        {
            _buffs.ApplyBuff(CreateSpec(duration: (Fixed64)2), 0, 1, _attributes, _effects);
            bool? natural = null;
            _buffs.OnBuffRemoved += (_, _, _, _, isNatural) => natural = isNatural;

            _buffs.Tick((Fixed64)3, _attributes, _effects);

            Assert.That(_buffs.ActiveCount, Is.EqualTo(0));
            Assert.That(natural, Is.True);
        }

        [Test]
        public void Tick_PartialTime_KeepsBuff()
        {
            _buffs.ApplyBuff(CreateSpec(duration: (Fixed64)5), 0, 1, _attributes, _effects);

            _buffs.Tick((Fixed64)2, _attributes, _effects);

            Assert.That(_buffs.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void Tick_OtherTargetAttributes_DoesNotAdvanceBuff()
        {
            _buffs.ApplyBuff(CreateSpec(duration: (Fixed64)1), 0, 1, _attributes, _effects);
            var other = new AttributeSet<int>();

            _buffs.Tick((Fixed64)10, other, _effects);

            Assert.That(_buffs.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void RemoveBuff_RemovesActiveAndFiresEvent()
        {
            BuffHandle handle = _buffs.ApplyBuff(CreateSpec(duration: (Fixed64)10), 0, 1, _attributes, _effects);
            bool? natural = null;
            _buffs.OnBuffRemoved += (_, _, _, _, isNatural) => natural = isNatural;

            Assert.That(_buffs.RemoveBuff(handle, _attributes, _effects), Is.True);
            Assert.That(_buffs.ActiveCount, Is.EqualTo(0));
            Assert.That(natural, Is.False);
        }

        [Test]
        public void RemoveBuff_UnknownHandle_ReturnsFalse()
        {
            Assert.That(_buffs.RemoveBuff(default(BuffHandle), _attributes, _effects), Is.False);
        }

        [Test]
        public void RemoveBuff_RollsBackApplyEffectsModifiers()
        {
            BuffHandle handle = _buffs.ApplyBuff(CreateAttackSpec(duration: (Fixed64)10), 0, 1, _attributes, _effects);
            Assert.That(_attributes.GetFinalValue(_atk), Is.EqualTo((Fixed64)20));

            Assert.That(_buffs.RemoveBuff(handle, _attributes, _effects), Is.True);

            Assert.That(_attributes.GetFinalValue(_atk), Is.EqualTo((Fixed64)10));
        }

        [Test]
        public void Tick_ExpiryRollsBackApplyEffectsModifiers()
        {
            _buffs.ApplyBuff(CreateAttackSpec(duration: (Fixed64)2), 0, 1, _attributes, _effects);
            Assert.That(_attributes.GetFinalValue(_atk), Is.EqualTo((Fixed64)20));

            _buffs.Tick((Fixed64)3, _attributes, _effects);

            Assert.That(_buffs.ActiveCount, Is.EqualTo(0));
            Assert.That(_attributes.GetFinalValue(_atk), Is.EqualTo((Fixed64)10));
        }

        [Test]
        public void ApplyBuff_Single_ReplaceRollsBackPreviousModifiers()
        {
            _buffs.ApplyBuff(CreateAttackSpec(duration: (Fixed64)10), 0, 1, _attributes, _effects);
            _buffs.ApplyBuff(CreateAttackSpec(duration: (Fixed64)10), 0, 1, _attributes, _effects);

            Assert.That(_attributes.GetFinalValue(_atk), Is.EqualTo((Fixed64)20));
        }

        [Test]
        public void RemoveBuff_Multi_RollsBackAllStackModifiers()
        {
            var spec = CreateAttackSpec(duration: (Fixed64)10, rule: BuffStackRule.Multi);
            _buffs.ApplyBuff(spec, 0, 1, _attributes, _effects);
            BuffHandle handle = _buffs.ApplyBuff(spec, 0, 1, _attributes, _effects);
            Assert.That(_attributes.GetFinalValue(_atk), Is.EqualTo((Fixed64)30));

            Assert.That(_buffs.RemoveBuff(handle, _attributes, _effects), Is.True);

            Assert.That(_attributes.GetFinalValue(_atk), Is.EqualTo((Fixed64)10));
        }
    }
}
