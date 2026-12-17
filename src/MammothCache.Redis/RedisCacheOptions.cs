namespace MammothCache
{
    /// <summary>
    /// How <see cref="RedisCacheDecorator"/> stores its keys.
    /// </summary>
    public class RedisCacheOptions
    {
        /// <summary>
        /// Put in front of every key, so applications sharing one Redis keep their keys apart, such as "my-app:".
        /// </summary>
        public string KeyPrefix { get; set; } = "";
    }
}
