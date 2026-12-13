#nullable enable

using System;
using System.IO;
using System.Text;

namespace HN.Framework.Core.Capability
{
    /// <summary>
    /// 文件存储实现，每个键对应根目录下的一个 UTF-8 文本文件。
    /// </summary>
    /// <remarks>
    /// 键名经 <see cref="Uri.EscapeDataString(string)"/> 转义后作为文件名，包含路径分隔符的键不会逃逸出根目录。
    /// 根目录由调用方指定，Unity 下通常为 <c>Application.persistentDataPath</c> 的子目录。不保证线程安全。
    /// </remarks>
    public sealed class FileStorageProvider : IStorageProvider
    {
        private const string FileExtension = ".dat";
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        /// <summary>
        /// 存储根目录的绝对路径。
        /// </summary>
        public string RootDirectory { get; }

        /// <summary>
        /// 初始化文件存储并创建根目录。
        /// </summary>
        /// <param name="rootDirectory">存储根目录，不存在时自动创建。</param>
        /// <exception cref="ArgumentNullException"><paramref name="rootDirectory"/> 为 null 时抛出。</exception>
        /// <exception cref="ArgumentException"><paramref name="rootDirectory"/> 为空或仅含空白字符时抛出。</exception>
        public FileStorageProvider(string rootDirectory)
        {
            if (rootDirectory == null)
            {
                throw new ArgumentNullException(nameof(rootDirectory));
            }

            if (string.IsNullOrWhiteSpace(rootDirectory))
            {
                throw new ArgumentException("Root directory must not be empty or whitespace.", nameof(rootDirectory));
            }

            RootDirectory = Path.GetFullPath(rootDirectory);
            Directory.CreateDirectory(RootDirectory);
        }

        /// <inheritdoc />
        public void Save(string key, string value)
        {
            ValidateKey(key);
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            File.WriteAllText(GetPath(key), value, Utf8);
        }

        /// <inheritdoc />
        public string? Load(string key)
        {
            ValidateKey(key);
            var path = GetPath(key);
            return File.Exists(path) ? File.ReadAllText(path, Utf8) : null;
        }

        /// <inheritdoc />
        public void Delete(string key)
        {
            ValidateKey(key);
            var path = GetPath(key);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private string GetPath(string key)
        {
            return Path.Combine(RootDirectory, Uri.EscapeDataString(key) + FileExtension);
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
