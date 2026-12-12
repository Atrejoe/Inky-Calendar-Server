using System;
using System.Threading;
using System.Threading.Tasks;
using StackExchange.Redis;

namespace InkyCal.Utils.RateLimiting
{
	/// <summary>
	/// A sliding-window rate limiter kept in Redis, so the limit is shared by all processes (pods) using the same Redis.
	/// Falls back to an in-process limiter (<see cref="LocalImageGenerationRateLimiter"/>) while Redis is unavailable.
	/// </summary>
	/// <remarks>
	/// The window is a sorted set of the claimed slots, scored by the time (in milliseconds, Redis server time,
	/// so the clocks of the pods do not matter) they were claimed. A Lua script atomically removes the slots that
	/// left the window and claims a slot when fewer than the limit remain, otherwise returns how long to wait.
	/// Waiting callers poll, so unlike <see cref="LocalImageGenerationRateLimiter"/> they are not served in order.
	/// </remarks>
	public sealed class RedisImageGenerationRateLimiter : IImageGenerationRateLimiter
	{
		/// <summary>
		/// The default Redis key of the sorted set holding the claimed slots.
		/// </summary>
		public const string DefaultKey = "inkycal:ratelimit:image-generation";

		// KEYS[1]: sorted set of claimed slots, ARGV[1]: permit limit, ARGV[2]: window (ms), ARGV[3]: unique slot id.
		// Returns 0 when a slot was claimed, otherwise the number of milliseconds until the oldest slot leaves the window.
		private const string Script = @"
local now = redis.call('TIME')
now = tonumber(now[1]) * 1000 + math.floor(tonumber(now[2]) / 1000)
local window = tonumber(ARGV[2])
redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', now - window)
if redis.call('ZCARD', KEYS[1]) < tonumber(ARGV[1]) then
	redis.call('ZADD', KEYS[1], now, ARGV[3])
	redis.call('PEXPIRE', KEYS[1], window)
	return 0
end
local oldest = redis.call('ZRANGE', KEYS[1], 0, 0, 'WITHSCORES')
return math.max(1, tonumber(oldest[2]) + window - now)";

		// Re-check at least this often, in case slots were released early (e.g. the key was removed).
		private static readonly TimeSpan MaxPollInterval = TimeSpan.FromSeconds(5);

		private readonly IDatabase _database;
		private readonly RedisKey _key;
		private readonly int _permitLimit;
		private readonly long _windowMilliseconds;
		private readonly LocalImageGenerationRateLimiter _fallback;

		/// <summary>
		/// Allows at most <paramref name="permitLimit"/> images per <paramref name="window"/>, across all processes using <paramref name="redis"/>.
		/// </summary>
		/// <param name="redis">The Redis connection.</param>
		/// <param name="permitLimit">The number of images allowed per <paramref name="window"/>.</param>
		/// <param name="window">The (sliding) time window.</param>
		/// <param name="key">The Redis key of the sorted set holding the claimed slots.</param>
		public RedisImageGenerationRateLimiter(IConnectionMultiplexer redis, int permitLimit, TimeSpan window, string key = DefaultKey)
		{
			ArgumentNullException.ThrowIfNull(redis);
			ArgumentOutOfRangeException.ThrowIfLessThan(permitLimit, 1);
			ArgumentOutOfRangeException.ThrowIfLessThan(window, TimeSpan.FromMilliseconds(1));
			ArgumentException.ThrowIfNullOrWhiteSpace(key);

			_database = redis.GetDatabase();
			_key = key;
			_permitLimit = permitLimit;
			_windowMilliseconds = (long)window.TotalMilliseconds;
			_fallback = new LocalImageGenerationRateLimiter(permitLimit, window);
		}

		/// <inheritdoc/>
		public async Task WaitAsync(CancellationToken cancellationToken)
		{
			while (true)
			{
				cancellationToken.ThrowIfCancellationRequested();

				long waitMilliseconds;
				try
				{
					// Scripts write, so they always go to the master
					var result = await _database.ScriptEvaluateAsync(
						Script,
						keys: new RedisKey[] { _key },
						values: new RedisValue[] { _permitLimit, _windowMilliseconds, Guid.NewGuid().ToString("N") },
						flags: CommandFlags.DemandMaster);
					waitMilliseconds = (long)result;
				}
				catch (Exception ex) when (ex is RedisException or TimeoutException)
				{
					ex.Log(severity: Severity.Warning);
					await _fallback.WaitAsync(cancellationToken);
					return;
				}

				if (waitMilliseconds <= 0)
					return;

				var wait = TimeSpan.FromMilliseconds(waitMilliseconds);
				await Task.Delay(wait < MaxPollInterval ? wait : MaxPollInterval, cancellationToken);
			}
		}
	}
}
