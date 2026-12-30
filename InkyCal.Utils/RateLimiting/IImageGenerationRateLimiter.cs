using System.Threading;
using System.Threading.Tasks;

namespace InkyCal.Utils.RateLimiting
{
	/// <summary>
	/// Limits the rate at which images are generated (e.g. by OpenAI).
	/// </summary>
	public interface IImageGenerationRateLimiter
	{
		/// <summary>
		/// Waits until an image may be generated, and claims that slot.
		/// </summary>
		/// <param name="cancellationToken">Cancels waiting.</param>
		/// <exception cref="System.OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled while waiting.</exception>
		Task WaitAsync(CancellationToken cancellationToken);
	}
}
