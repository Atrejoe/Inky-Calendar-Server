using System;
using System.Threading;
using System.Threading.RateLimiting;
using System.Threading.Tasks;

namespace InkyCal.Utils.RateLimiting
{
	/// <summary>
	/// An in-process sliding-window rate limiter. The limit applies per process (pod):
	/// with multiple replicas the overall rate is the limit times the number of replicas,
	/// use <see cref="RedisImageGenerationRateLimiter"/> to share the limit.
	/// </summary>
	public sealed class LocalImageGenerationRateLimiter : IImageGenerationRateLimiter
	{
		private readonly SlidingWindowRateLimiter _rateLimiter;

		/// <summary>
		/// Allows at most <paramref name="permitLimit"/> images per <paramref name="window"/>.
		/// </summary>
		/// <param name="permitLimit">The number of images allowed per <paramref name="window"/>.</param>
		/// <param name="window">The (sliding) time window.</param>
		public LocalImageGenerationRateLimiter(int permitLimit, TimeSpan window)
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(permitLimit, 1);
			ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(window, TimeSpan.Zero);

			_rateLimiter = new SlidingWindowRateLimiter(
				new SlidingWindowRateLimiterOptions
				{
					Window = window,
					PermitLimit = permitLimit,
					QueueLimit = 100,
					QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
					SegmentsPerWindow = 60
				});
		}

		/// <inheritdoc/>
		public async Task WaitAsync(CancellationToken cancellationToken)
		{
			using var lease = await _rateLimiter.AcquireAsync(cancellationToken: cancellationToken);
			if (!lease.IsAcquired)
				throw new InvalidOperationException("Could not acquire image-generation rate-limit slot.");
		}
	}
}
