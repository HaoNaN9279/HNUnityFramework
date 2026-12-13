#nullable enable

using System;
using System.Collections.Generic;

namespace HN.Framework.Core.Capability
{
    /// <summary>
    /// 内存存储实现，键值保存在进程内字典中，进程结束即丢失。
    /// </summary>
    /// <remarks>
    /// 适合测试、临时数据，或不要求持久化的默认实现。不保证线程安全。
    /// </remarks>
    public sealed class MemoryStorageProvider : IStorageProvider
    {
        private readonly Dictionary<string, string> _entries = new();

        /// <inheritdoc />
        public void Save(string key, string value)
        {
            ValidateKey(key);
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            _entries[key] = value;
        }

        /// <inheritdoc />
        public string? Load(string key)
        {
            ValidateKey(key);
            return _entries.TryGetValue(key, out var value) ? value : null;
        }

        /// <inheritdoc />
        public void Delete(string key)
        {
            ValidateKey(key);
            _entries.Remove(key);
        }

        private static void ValidateKey(string key)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Key must not be empty or whitespace.", nameof(key));
            }
        }
    }
}
