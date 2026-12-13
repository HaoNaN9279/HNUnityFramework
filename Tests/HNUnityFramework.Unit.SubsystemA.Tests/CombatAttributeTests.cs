using System;
using System.Collections.Generic;
using FixedMathSharp;
using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Combat;

namespace HN.FrameworkTest.Tests.Unit.SubsystemA
{
    /// <summary>
    /// Combat 属性系统测试：基础值、Modifier 计算顺序、句柄移除与事件。
    /// </summary>
    [TestFixture]
    public class CombatAttributeTests
    {
        private AttributeTypeManager _manager;
        private AttributeType _hp;
        private AttributeType _atk;

        [SetUp]
        public void SetUp()
        {
            _manager = new AttributeTypeManager();
            _manager.LoadFromDefinitions(new List<AttributeDefinition>
            {
                new AttributeDefinition { Id = 1, Name = "HP", InitialValue = (Fixed64)100 },
                new AttributeDefinition { Id = 2, Name = "ATK", InitialValue = (Fixed64)10 },
            });
            _hp = _manager.GetType("HP");
            _atk = _manager.GetType("ATK");
        }

        [Test]
        public void Manager_LoadsDefinitionsAndResolvesByName()
        {
            Assert.That(_manager.Count, Is.EqualTo(2));
            Assert.That(_hp.IsValid, Is.True);
            Assert.That(_manager.TryGetType("ATK", out AttributeType atk), Is.True);
            Assert.That(atk, Is.EqualTo(_atk));
            Assert.That(_manager.TryGetType("Missing", out _), Is.False);
        }

        [Test]
        public void Manager_UnknownName_Throws()
        {
            Assert.Throws<KeyNotFoundException>(() => _manager.GetType("Missing"));
        }

        [Test]
        public void Manager_Freeze_RejectsFurtherLoad()
        {
            _manager.Freeze();

            Assert.That(_manager.IsFrozen, Is.True);
            Assert.Throws<InvalidOperationException>(() => _manager.LoadFromDefinitions(new List<AttributeDefinition>()));
        }

        [Test]
        public void AttributeSet_InitializeFromDefinitions_SetsBaseAndFinal()
        {
            var set = new AttributeSet<int>();
            set.InitializeFromDefinitions(new List<AttributeDefinition>
            {
                new AttributeDefinition { Id = 1, Name = "HP", InitialValue = (Fixed64)100 },
            });

            Assert.That(set.GetBaseValue(_hp), Is.EqualTo((Fixed64)100));
            Assert.That(set.GetFinalValue(_hp), Is.EqualTo((Fixed64)100));
        }

        [Test]
        public void AttributeSet_UnknownType_ReturnsZero()
        {
            var set = new AttributeSet<int>();
            var unknown = _manager.GetType("ATK");

            Assert.That(set.GetBaseValue(unknown), Is.EqualTo(Fixed64.Zero));
            Assert.That(set.GetFinalValue(unknown), Is.EqualTo(Fixed64.Zero));
        }

        [Test]
        public void AttributeSet_InvalidType_ThrowsOnSet()
        {
            var set = new AttributeSet<int>();

            Assert.Throws<ArgumentException>(() => set.SetBaseValue(AttributeType.Empty, (Fixed64)1));
        }

        [Test]
        public void Modifier_AddAppliesAfterOverride()
        {
            var set = new AttributeSet<int>();
            set.SetBaseValue(_hp, (Fixed64)100);

            set.AddModifier(_hp, new Modifier<int>(1, ModifierOp.Override, (Fixed64)50, 1));
            set.AddModifier(_hp, new Modifier<int>(2, ModifierOp.Add, (Fixed64)20, 0));

            Assert.That(set.GetFinalValue(_hp), Is.EqualTo((Fixed64)70));
        }

        [Test]
        public void Modifier_MultiplyAppliedAfterAddByPriority()
        {
            var set = new AttributeSet<int>();
            set.SetBaseValue(_hp, (Fixed64)10);
            set.AddModifier(_hp, new Modifier<int>(1, ModifierOp.Multiply, (Fixed64)2, 0));
            set.AddModifier(_hp, new Modifier<int>(2, ModifierOp.Add, (Fixed64)5, 0));

            Assert.That(set.GetFinalValue(_hp), Is.EqualTo((Fixed64)30));
        }

        [Test]
        public void Modifier_MinAndMaxCapClampResult()
        {
            var set = new AttributeSet<int>();
            set.SetBaseValue(_hp, (Fixed64)100);
            set.AddModifier(_hp, new Modifier<int>(1, ModifierOp.MinCap, (Fixed64)80, 0));
            set.AddModifier(_hp, new Modifier<int>(2, ModifierOp.MaxCap, (Fixed64)120, 0));

            Assert.That(set.GetFinalValue(_hp), Is.EqualTo((Fixed64)100));

            set.AddModifier(_hp, new Modifier<int>(3, ModifierOp.Add, (Fixed64)100, 0));
            Assert.That(set.GetFinalValue(_hp), Is.EqualTo((Fixed64)120));
        }

        [Test]
        public void Modifier_OverrideHighestPriorityWins()
        {
            var set = new AttributeSet<int>();
            set.SetBaseValue(_hp, (Fixed64)100);
            set.AddModifier(_hp, new Modifier<int>(1, ModifierOp.Override, (Fixed64)30, 1));
            set.AddModifier(_hp, new Modifier<int>(2, ModifierOp.Override, (Fixed64)60, 5));

            Assert.That(set.GetFinalValue(_hp), Is.EqualTo((Fixed64)60));
        }

        [Test]
        public void RemoveModifier_RevertsValue()
        {
            var set = new AttributeSet<int>();
            set.SetBaseValue(_hp, (Fixed64)100);
            ModifierHandle handle = set.AddModifier(_hp, new Modifier<int>(1, ModifierOp.Add, (Fixed64)25, 0));
            Assert.That(set.GetFinalValue(_hp), Is.EqualTo((Fixed64)125));

            Assert.That(set.RemoveModifier(handle), Is.True);
            Assert.That(set.GetFinalValue(_hp), Is.EqualTo((Fixed64)100));
            Assert.That(set.RemoveModifier(handle), Is.False);
        }

        [Test]
        public void RemoveModifier_InvalidHandle_ReturnsFalse()
        {
            var set = new AttributeSet<int>();

            Assert.That(set.RemoveModifier(ModifierHandle.Invalid), Is.False);
        }

        [Test]
        public void SetBaseValue_Change_FiresOnValueChangedWithFinalValue()
        {
            var set = new AttributeSet<int>();
            set.SetBaseValue(_hp, (Fixed64)100);
            set.AddModifier(_hp, new Modifier<int>(1, ModifierOp.Add, (Fixed64)50, 0));

            Fixed64 observed = Fixed64.Zero;
            set.OnValueChanged += (type, oldValue, newValue) => observed = newValue;

            set.SetBaseValue(_hp, (Fixed64)10);

            Assert.That(observed, Is.EqualTo((Fixed64)60));
        }

        [Test]
        public void SetBaseValue_SameValue_DoesNotFireEvent()
        {
            var set = new AttributeSet<int>();
            set.SetBaseValue(_hp, (Fixed64)100);
            int fired = 0;
            set.OnValueChanged += (_, _, _) => fired++;

            set.SetBaseValue(_hp, (Fixed64)100);

            Assert.That(fired, Is.EqualTo(0));
        }

        [Test]
        public void AddModifier_StacksSameSource()
        {
            var set = new AttributeSet<int>();
            set.SetBaseValue(_hp, (Fixed64)100);
            set.AddModifier(_hp, new Modifier<int>(7, ModifierOp.Add, (Fixed64)5, 0));
            set.AddModifier(_hp, new Modifier<int>(7, ModifierOp.Add, (Fixed64)5, 0));

            Assert.That(set.GetFinalValue(_hp), Is.EqualTo((Fixed64)110));
        }

        [Test]
        public void GetAllAttributeTypes_ReturnsRegisteredTypes()
        {
            var set = new AttributeSet<int>();
            set.SetBaseValue(_hp, (Fixed64)1);
            set.SetBaseValue(_atk, (Fixed64)1);

            Assert.That(set.GetAllAttributeTypes(), Is.EquivalentTo(new[] { _hp, _atk }));
        }
    }
}
