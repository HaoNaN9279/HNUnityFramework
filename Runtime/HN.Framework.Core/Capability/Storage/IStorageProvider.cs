namespace HN.Framework.Core.Capability
{
    /// <summary>
    /// 键值持久化存储接口，框架内由 <see cref="FileStorageProvider"/> 与 <see cref="MemoryStorageProvider"/> 实现。
    /// </summary>
    /// <remarks>实现不要求线程安全。</remarks>
    public interface IStorageProvider
    {
        /// <summary>
        /// 保存键值；键已存在时覆盖。
        /// </summary>
        /// <param name="key">非空键名。</param>
        /// <param name="value">要保存的字符串值，不可为 null。</param>
        void Save(string key, string value);

        /// <summary>
        /// 读取键值。
        /// </summary>
        /// <param name="key">非空键名。</param>
        /// <returns>已保存的值；键不存在时返回 null。</returns>
        string Load(string key);

        /// <summary>
        /// 删除键值；键不存在时不做任何操作。
        /// </summary>
        /// <param name="key">非空键名。</param>
        void Delete(string key);
    }
}
