using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using InkyCal.Utils.Caching;
using Xunit;

namespace InkyCal.Utils.Tests
{
	public class MemoryCacheServiceTests
	{
		private static readonly TimeSpan Expiration = TimeSpan.FromMinutes(1);

		[Fact]
		public async Task GetOrCreateAsync_ConcurrentRequests_CreateValueOnce()
		{
			var cache = new MemoryCacheService();
			var calls = 0;
			var release = new TaskCompletionSource();

			async Task<byte[]> Factory()
			{
				Interlocked.Increment(ref calls);
				await release.Task;
				return [1, 2, 3];
			}

			var requests = Enumerable.Range(0, 10)
				.Select(_ => Task.Run(() => cache.GetOrCreateAsync("key", Factory, Expiration)))
				.ToArray();

			// Let all requests reach the cache before the creation completes
			await Task.Delay(200);
			release.SetResult();
			var results = await Task.WhenAll(requests);

			Assert.Equal(1, calls);
			Assert.All(results, result => Assert.Equal(new byte[] { 1, 2, 3 }, result));
		}

		[Fact]
		public async Task GetOrCreateAsync_CachedValue_IsNotCreatedAgain()
		{
			var cache = new MemoryCacheService();
			var calls = 0;
			Task<byte[]> Factory() => Task.FromResult(new byte[] { (byte)Interlocked.Increment(ref calls) });

			var first = await cache.GetOrCreateAsync("key", Factory, Expiration);
			var second = await cache.GetOrCreateAsync("key", Factory, Expiration);

			Assert.Equal(1, calls);
			Assert.Equal(first, second);
		}

		[Fact]
		public async Task GetOrCreateAsync_Failure_IsNotCached()
		{
			var cache = new MemoryCacheService();

			await Assert.ThrowsAsync<InvalidOperationException>(
				() => cache.GetOrCreateAsync<string>("key", () => throw new InvalidOperationException(), Expiration));

			var value = await cache.GetOrCreateAsync("key", () => Task.FromResult(new byte[] { 42 }), Expiration);

			Assert.Equal(new byte[] { 42 }, value);
		}
	}
}
