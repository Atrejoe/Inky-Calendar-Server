using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using InkyCal.Utils.RateLimiting;
using StackExchange.Redis;
using Xunit;

namespace InkyCal.Utils.Tests
{
	public class ImageGenerationRateLimiterTests
	{
		[Fact]
		public async Task Local_AllowsPermitLimitWithinWindow()
		{
			var sut = new LocalImageGenerationRateLimiter(2, TimeSpan.FromMinutes(1));

			var stopwatch = Stopwatch.StartNew();
			await sut.WaitAsync(CancellationToken.None);
			await sut.WaitAsync(CancellationToken.None);

			Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5), $"Took {stopwatch.Elapsed}");
		}

		[Fact]
		public async Task Local_WaitsWhenPermitLimitReached()
		{
			var sut = new LocalImageGenerationRateLimiter(1, TimeSpan.FromMinutes(1));
			await sut.WaitAsync(CancellationToken.None);

			using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
			await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.WaitAsync(cancellation.Token));
		}

		[Theory]
		[InlineData(0, 30)]
		[InlineData(2, 0)]
		public void Local_RejectsInvalidLimits(int permitLimit, int windowSeconds)
			=> Assert.Throws<ArgumentOutOfRangeException>(() => new LocalImageGenerationRateLimiter(permitLimit, TimeSpan.FromSeconds(windowSeconds)));

		[Fact]
		public async Task Redis_FallsBackToLocalLimiter_WhenRedisIsUnavailable()
		{
			// Nothing listens on port 1, fail fast instead of queueing commands until Redis is reachable
			var options = ConfigurationOptions.Parse("127.0.0.1:1,abortConnect=false,connectTimeout=100,connectRetry=0");
			options.BacklogPolicy = BacklogPolicy.FailFast;
			using var redis = await ConnectionMultiplexer.ConnectAsync(options);

			var sut = new RedisImageGenerationRateLimiter(redis, 1, TimeSpan.FromMinutes(1));

			await sut.WaitAsync(CancellationToken.None);

			// The fallback enforces the limit too
			using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
			await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.WaitAsync(cancellation.Token));
		}
	}
}
