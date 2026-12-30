using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;

namespace InkyCal.Utils.Caching
{
	/// <summary>
	/// In-memory cache implementation using Microsoft.Extensions.Caching.Memory
	/// </summary>
	public class MemoryCacheService : IImageCacheService
	{
		private readonly MemoryCache _cache;
		private long _approximateSize;

		/// <summary>
		/// Values being created, so concurrent requests for the same key share one creation
		/// (e.g. one OpenAI call for an AI-generated image), without holding a lock while creating.
		/// A lock would deadlock, as panels render their sub-panels while being rendered themselves.
		/// </summary>
		private readonly ConcurrentDictionary<object, Lazy<Task<byte[]>>> _creating = new();

		/// <summary>
		/// Initializes a new instance of the <see cref="MemoryCacheService"/> class.
		/// </summary>
		/// <param name="sizeLimit">The maximum size of the cache in bytes (default: 500 MB).</param>
		public MemoryCacheService(long sizeLimit = 1024 * 1024 * 500)
		{
			_cache = new MemoryCache(new MemoryCacheOptions()
			{
				SizeLimit = sizeLimit,
			});
		}

		/// <inheritdoc/>
		public Task<(bool Found, byte[] Value)> TryGetValueAsync(string key)
		{
			var found = _cache.TryGetValue(key, out byte[] value);
			return Task.FromResult((found, value));
		}
		
		/// <inheritdoc/>
		public Task<(bool Found, byte[] Value)> TryGetValueAsync<T>(T key) where T : IEquatable<T>
		{
			var found = _cache.TryGetValue(key, out byte[] value);
			return Task.FromResult((found, value));
		}

		/// <inheritdoc/>
		public Task SetAsync<T>(T key, byte[] value, TimeSpan expiration) where T : IEquatable<T>
		{
			Set(key, value, expiration);
			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task SetAsync(string key, byte[] value, TimeSpan expiration)
		{
			Set(key, value, expiration);
			return Task.CompletedTask;
		}

		private void Set(object key, byte[] value, TimeSpan expiration)
		{
			var actualSize = value?.Length ?? 0;

			var cacheEntryOptions = new MemoryCacheEntryOptions()
				.SetAbsoluteExpiration(expiration)
				.RegisterPostEvictionCallback((k, v, reason, state) =>
				{
					// Decrease size when item is evicted
					if (v is byte[] bytes)
						Interlocked.Add(ref _approximateSize, -bytes.Length);
				});

			if (actualSize > 0)
				cacheEntryOptions.SetSize(actualSize);

			_cache.Set(key, value, cacheEntryOptions);

			// Track approximate size
			Interlocked.Add(ref _approximateSize, actualSize);
		}

		/// <inheritdoc/>
		/// <remarks>Concurrent requests for the same key create the value once. Failures are not cached.</remarks>
		public Task<byte[]> GetOrCreateAsync(string key, Func<Task<byte[]>> factory, TimeSpan expiration)
			=> GetOrCreateCoreAsync(key, factory, expiration);

		/// <inheritdoc/>
		/// <remarks>Concurrent requests for the same key create the value once. Failures are not cached.</remarks>
		public Task<byte[]> GetOrCreateAsync<T>(T key, Func<Task<byte[]>> factory, TimeSpan expiration) where T : IEquatable<T>
			=> GetOrCreateCoreAsync(key, factory, expiration);

		private async Task<byte[]> GetOrCreateCoreAsync(object key, Func<Task<byte[]>> factory, TimeSpan expiration)
		{
			ArgumentNullException.ThrowIfNull(key);
			ArgumentNullException.ThrowIfNull(factory);

			if (_cache.TryGetValue(key, out byte[] cached))
				return cached;

			var creation = new Lazy<Task<byte[]>>(() => CreateAndCacheAsync(key, factory, expiration));
			var shared = _creating.GetOrAdd(key, creation);
			try
			{
				return await shared.Value;
			}
			finally
			{
				// Only the request that added the creation removes it, once it completed (cached or failed)
				if (ReferenceEquals(shared, creation))
					_creating.TryRemove(KeyValuePair.Create(key, creation));
			}
		}

		private async Task<byte[]> CreateAndCacheAsync(object key, Func<Task<byte[]>> factory, TimeSpan expiration)
		{
			// The value may have been cached between the cache read and starting this creation
			if (_cache.TryGetValue(key, out byte[] cached))
				return cached;

			var value = await factory();
			Set(key, value, expiration);
			return value;
		}

		/// <inheritdoc/>
		public int Count() => _cache.Count;

		/// <inheritdoc/>
		public long GetApproximateSize() => Interlocked.Read(ref _approximateSize);
	}
}
