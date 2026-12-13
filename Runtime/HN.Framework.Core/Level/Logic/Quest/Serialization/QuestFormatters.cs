#nullable enable

using MemoryPack;
using MemoryPack.Internal;
using System.Collections.Generic;
using FixedMathSharp;

namespace HN.Framework.Core.Level.Logic.Quest.Serialization
{
    /// <summary>
    /// Quest 模块的 MemoryPack 格式化器注册入口。
    /// HN.Framework.Core 未启用 MemoryPack 源生成器，Quest 运行时类型需手写格式化器。
    /// 调用 RegisterAll() 在启动时注册全部格式化器，幂等操作。
    /// </summary>
    public static class QuestFormatters
    {
        private static bool _registered;

        /// <summary>
        /// 注册全部 Quest 模块的 MemoryPack 格式化器。幂等安全。
        /// </summary>
        public static void RegisterAll()
        {
            if (_registered) return;
            _registered = true;

            MemoryPackFormatterProvider.Register(new QuestInstanceFormatter());
            MemoryPackFormatterProvider.Register(new AchievementInstanceFormatter());
            MemoryPackFormatterProvider.Register(new CounterStateFormatter());
        }

        /// <summary>
        /// 重置注册状态（仅测试使用）。
        /// </summary>
        internal static void ResetRegistration()
        {
            _registered = false;
        }

        /// <summary>
        /// 写入可空 Fixed64：1 字节存在标记 + 原始 long 值。
        /// 不依赖 Fixed64Formatter，避免调用方必须先注册 FixedMathSharp 格式化器。
        /// </summary>
        private static void WriteNullableFixed64<TBufferWriter>(ref MemoryPackWriter<TBufferWriter> writer, Fixed64? value)
            where TBufferWriter : class, System.Buffers.IBufferWriter<byte>
        {
            if (!value.HasValue)
            {
                writer.WriteUnmanaged((byte)0);
                return;
            }

            writer.WriteUnmanaged((byte)1);
            writer.WriteUnmanaged(value.Value.m_rawValue);
        }

        /// <summary>
        /// 读取可空 Fixed64。
        /// </summary>
        private static Fixed64? ReadNullableFixed64(ref MemoryPackReader reader)
        {
            reader.ReadUnmanaged(out byte hasValue);
            if (hasValue == 0) return null;

            reader.ReadUnmanaged(out long raw);
            return new Fixed64(raw);
        }

        /// <summary>
        /// 写入 Progress 字典：1 字节存在标记 + 条目数 + 键值对。
        /// 手写以避开字典格式化器的注册依赖。
        /// </summary>
        private static void WriteProgress<TBufferWriter>(ref MemoryPackWriter<TBufferWriter> writer, Dictionary<string, int>? progress)
            where TBufferWriter : class, System.Buffers.IBufferWriter<byte>
        {
            if (progress == null)
            {
                writer.WriteUnmanaged((byte)0);
                return;
            }

            writer.WriteUnmanaged((byte)1);
            writer.WriteUnmanaged(progress.Count);
            foreach (var pair in progress)
            {
                writer.WriteValue(pair.Key);
                writer.WriteUnmanaged(pair.Value);
            }
        }

        /// <summary>
        /// 读取 Progress 字典。
        /// </summary>
        private static Dictionary<string, int>? ReadProgress(ref MemoryPackReader reader)
        {
            reader.ReadUnmanaged(out byte hasValue);
            if (hasValue == 0) return null;

            reader.ReadUnmanaged(out int count);
            var progress = new Dictionary<string, int>(count);
            for (int i = 0; i < count; i++)
            {
                string key = reader.ReadValue<string>();
                reader.ReadUnmanaged(out int value);
                progress[key] = value;
            }

            return progress;
        }

        /// <summary>
        /// QuestInstance 格式化器。字段顺序与 MemoryPackOrder 一致。
        /// </summary>
        [Preserve]
        private sealed class QuestInstanceFormatter : MemoryPackFormatter<QuestInstance>
        {
            public override void Serialize<TBufferWriter>(ref MemoryPackWriter<TBufferWriter> writer, ref QuestInstance? value)
            {
                if (value == null)
                {
                    writer.WriteNullObjectHeader();
                    return;
                }

                writer.WriteObjectHeader(6);
                writer.WriteUnmanaged(value.QuestId);
                writer.WriteUnmanaged((byte)value.State);
                writer.WriteUnmanaged(value.StartTime.m_rawValue);
                WriteProgress(ref writer, value.Progress);
                writer.WriteUnmanaged(value.RepeatCount);
                WriteNullableFixed64(ref writer, value.TimeRemaining);
            }

            public override void Deserialize(ref MemoryPackReader reader, ref QuestInstance? value)
            {
                if (!reader.TryReadObjectHeader(out byte count))
                {
                    value = null;
                    return;
                }

                int questId = 0;
                QuestState state = QuestState.Locked;
                long startTimeRaw = 0;
                Dictionary<string, int>? progress = null;
                int repeatCount = 0;
                Fixed64? timeRemaining = null;

                if (count >= 1) reader.ReadUnmanaged(out questId);
                if (count >= 2)
                {
                    reader.ReadUnmanaged(out byte stateValue);
                    state = (QuestState)stateValue;
                }
                if (count >= 3) reader.ReadUnmanaged(out startTimeRaw);
                if (count >= 4) progress = ReadProgress(ref reader);
                if (count >= 5) reader.ReadUnmanaged(out repeatCount);
                if (count >= 6) timeRemaining = ReadNullableFixed64(ref reader);

                value = new QuestInstance
                {
                    QuestId = questId,
                    State = state,
                    StartTime = new Fixed64(startTimeRaw),
                    Progress = progress,
                    RepeatCount = repeatCount,
                    TimeRemaining = timeRemaining
                };
            }
        }

        /// <summary>
        /// AchievementInstance 格式化器。字段顺序与 MemoryPackOrder 一致。
        /// </summary>
        [Preserve]
        private sealed class AchievementInstanceFormatter : MemoryPackFormatter<AchievementInstance>
        {
            public override void Serialize<TBufferWriter>(ref MemoryPackWriter<TBufferWriter> writer, ref AchievementInstance? value)
            {
                if (value == null)
                {
                    writer.WriteNullObjectHeader();
                    return;
                }

                writer.WriteObjectHeader(5);
                writer.WriteUnmanaged(value.AchievementId);
                writer.WriteUnmanaged((byte)value.State);
                writer.WriteUnmanaged(value.ProgressPercent);
                WriteNullableFixed64(ref writer, value.CompletedTime);
                WriteNullableFixed64(ref writer, value.ClaimedTime);
            }

            public override void Deserialize(ref MemoryPackReader reader, ref AchievementInstance? value)
            {
                if (!reader.TryReadObjectHeader(out byte count))
                {
                    value = null;
                    return;
                }

                int achievementId = 0;
                AchievementState state = AchievementState.Hidden;
                float progressPercent = 0f;
                Fixed64? completedTime = null;
                Fixed64? claimedTime = null;

                if (count >= 1) reader.ReadUnmanaged(out achievementId);
                if (count >= 2)
                {
                    reader.ReadUnmanaged(out byte stateValue);
                    state = (AchievementState)stateValue;
                }
                if (count >= 3) reader.ReadUnmanaged(out progressPercent);
                if (count >= 4) completedTime = ReadNullableFixed64(ref reader);
                if (count >= 5) claimedTime = ReadNullableFixed64(ref reader);

                value = new AchievementInstance
                {
                    AchievementId = achievementId,
                    State = state,
                    ProgressPercent = progressPercent,
                    CompletedTime = completedTime,
                    ClaimedTime = claimedTime
                };
            }
        }

        /// <summary>
        /// CounterState 格式化器。字段顺序与 MemoryPackOrder 一致。
        /// </summary>
        [Preserve]
        private sealed class CounterStateFormatter : MemoryPackFormatter<CounterState>
        {
            public override void Serialize<TBufferWriter>(ref MemoryPackWriter<TBufferWriter> writer, ref CounterState? value)
            {
                if (value == null)
                {
                    writer.WriteNullObjectHeader();
                    return;
                }

                writer.WriteObjectHeader(5);
                writer.WriteUnmanaged(value.ConditionId);
                writer.WriteUnmanaged(value.CurrentCount);
                writer.WriteUnmanaged(value.TargetCount);
                writer.WriteUnmanaged(value.IsCompleted ? (byte)1 : (byte)0);
                writer.WriteUnmanaged(value.IsFailed ? (byte)1 : (byte)0);
            }

            public override void Deserialize(ref MemoryPackReader reader, ref CounterState? value)
            {
                if (!reader.TryReadObjectHeader(out byte count))
                {
                    value = null;
                    return;
                }

                int conditionId = 0;
                int currentCount = 0;
                int targetCount = 0;
                bool isCompleted = false;
                bool isFailed = false;

                if (count >= 1) reader.ReadUnmanaged(out conditionId);
                if (count >= 2) reader.ReadUnmanaged(out currentCount);
                if (count >= 3) reader.ReadUnmanaged(out targetCount);
                if (count >= 4)
                {
                    reader.ReadUnmanaged(out byte completedValue);
                    isCompleted = completedValue != 0;
                }
                if (count >= 5)
                {
                    reader.ReadUnmanaged(out byte failedValue);
                    isFailed = failedValue != 0;
                }

                value = new CounterState
                {
                    ConditionId = conditionId,
                    CurrentCount = currentCount,
                    TargetCount = targetCount,
                    IsCompleted = isCompleted,
                    IsFailed = isFailed
                };
            }
        }
    }
}
