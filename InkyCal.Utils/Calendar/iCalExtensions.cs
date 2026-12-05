using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Microsoft.Extensions.Caching.Memory;
using Sentry;
using InkyCal.Utils.Caching;
using StackExchange.Profiling;

namespace InkyCal.Utils.Calendar
{

	/// <summary>
	/// A helper class for obtaining calender info
	/// </summary>
	public static partial class ICalExtensions
	{
		private static readonly HttpClient client = new HttpClient();
		private static IStringCacheService _cache;

		/// <summary>
		/// Sets the cache service to use. Must be called before using GetCalendars.
		/// </summary>
		/// <param name="cacheService">The cache service to use.</param>
		public static void SetCacheService(IStringCacheService cacheService)
		{
			_cache = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
		}

		internal static async Task<List<Event>> GetEvents(IEnumerable<Uri> ICalUrls, StringBuilder sbErrors)
		{
			sbErrors ??= new StringBuilder();

			var urls = ICalUrls.ToArray();

			if (urls.Length == 0)
				return [];

			CalendarCollection calendars;
			using (MiniProfiler.Current.Step($"Gather {urls.Length:n0} calendars"))
				calendars = await urls.GetCalendars(sbErrors);

			var date = DateTime.Now.Date;
			return GetEvents(calendars, date, sbErrors);
		}

		/// <summary>
		/// Method for obtaining events, without external, data-obtaining logic, making
		/// </summary>
		/// <param name="calendars">The calendars.</param>
		/// <param name="date">The date.</param>
		/// <param name="sbErrors">The sb errors.</param>
		/// <returns></returns>
		internal static List<Event> GetEvents(CalendarCollection calendars, DateTime date, StringBuilder sbErrors)
		{
			const int maxEvents = 60;

			var items = new List<Event>();

			using (MiniProfiler.Current.Step($"Gathering at most {maxEvents} events within 2 years"))
			{
				List<Occurrence> occurrences;
				using (MiniProfiler.Current.Step($"Gathering occurrences between {date:d} and {DateTime.Now.AddYears(2):d}"))
					occurrences = calendars
						.GetOccurrences(new CalDateTime(DateTime.SpecifyKind(date, DateTimeKind.Unspecified), null, false))
						.TakeWhileBefore(new CalDateTime(DateTime.SpecifyKind(DateTime.Now.AddYears(2), DateTimeKind.Unspecified)))
						.ToList();

				using (MiniProfiler.Current.Step($"Converting {Math.Min(occurrences.Count, maxEvents):n0} events"))
					items.AddRange(occurrences
								.OrderBy(x => x.Period.StartTime?.AsUtc)
								.SelectMany(x => ExpandOccurrence(x, date, maxEvents))
								.OrderBy(x => x.Date)
								.ThenBy(x => x.Start)
								.ThenBy(x => x.End)
								.Take(maxEvents)
								.ToArray());
			}


			// Below condition should mostly be true, but it is possible that all calendars are empty
			// I do not yet have looked into the SonarQube rule to see if it is applicable here
			if (items.Count == 0)
				sbErrors.AppendLine($"No events in {calendars.Count:n0} calendars");

			return items.Distinct().ToList();
		}

		/// <summary>
		/// Lists an occurrence as an <see cref="Event"/> per day it spans (multi-day periods are listed per day), from <paramref name="date"/> on.
		/// </summary>
		private static List<Event> ExpandOccurrence(Occurrence occurrence, DateTime date, int maxEvents)
		{
			var result = new List<Event>();

			if (occurrence.Source is not CalendarEvent calendarEvent)
				return result;

			var startTime = occurrence.Period.StartTime;
			var startLocal = startTime.ToSystemLocal();
			// Period.EndTime is null in Ical.Net v5; compute it from StartTime + EffectiveDuration
			var endTime = occurrence.Period.EffectiveDuration.HasValue ? startTime?.Add(occurrence.Period.EffectiveDuration.Value) : null;
			var endLocal = endTime.ToSystemLocal();

			for (var thisDate = date; result.Count < maxEvents && (endLocal is null || thisDate < endLocal); thisDate = thisDate.AddDays(1))
			{
				var hasOverlap = startLocal is null || thisDate >= startLocal.Value.Date;
				if (!hasOverlap)
					continue;

				var isAllDay = calendarEvent.IsAllDay
					|| (startLocal <= thisDate && endLocal >= thisDate.AddDays(1));

				result.Add(new Event()
				{
					Date = thisDate,
					//This needs clearer thought:
					//The calender is set to a time zone
					//Events can be in a specific timezone and can have a location
					//Display of events often have the perspective from a specific time zone.
					Start = isAllDay ? null : GetStartTimeOfDay(startTime, startLocal, thisDate),
					End = isAllDay ? null : GetEndTimeOfDay(endTime, endLocal, thisDate),
					Summary = calendarEvent.Summary,
					CalendarName = (string)calendarEvent.Properties["X-WR-CALNAME"]?.Value
				});
			}

			return result;
		}

		/// <summary>
		/// The start time of an event on <paramref name="date"/>: midnight when it started on an earlier day.
		/// </summary>
		private static TimeSpan GetStartTimeOfDay(CalDateTime startTime, DateTime? startLocal, DateTime date)
		{
			if (startLocal < date)
				return TimeSpan.Zero;

			return (startTime?.IsUtc == true
				? TimeZoneInfo.ConvertTimeFromUtc(startTime.AsUtc, TimeZoneInfo.Local) //Convert UTC to local, todo: make timezone of panel configurable?
				: startTime?.Value ?? date                                             //When timezone has been specified show as local time, do not touch
				).TimeOfDay;
		}

		/// <summary>
		/// The end time of an event on <paramref name="date"/>: 24:00 when it ends on a later day.
		/// </summary>
		private static TimeSpan GetEndTimeOfDay(CalDateTime endTime, DateTime? endLocal, DateTime date)
		{
			if (endLocal >= date.AddDays(1))
				return TimeSpan.FromHours(24);

			return (endTime?.IsUtc == true
				? TimeZoneInfo.ConvertTimeFromUtc(endTime.AsUtc, TimeZoneInfo.Local) //Convert UTC to local, todo: make timezone of panel configurable?
				: endTime?.Value ?? date.AddDays(1)                                  //When timezone has been specified show as local time, do not touch
				).TimeOfDay;
		}

		/// <summary>
		/// Get 
		/// </summary>
		/// <param name="ICalUrls"></param>
		/// <param name="errors"></param>
		/// <returns></returns>
		[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Contains catch-all-and-log logic")]
		public static async Task<CalendarCollection> GetCalendars(this IEnumerable<Uri> ICalUrls, StringBuilder errors)
		{
			var sw = Stopwatch.StartNew();
			var span = SentrySdk.GetSpan()?.StartChild("calendar.fetch", "iCal");

			// CalendarCollection is not thread-safe: load concurrently, add afterwards (which also keeps the order deterministic)
			var tasks = ICalUrls.Select((iCalUrl, index) =>
				Task.Run(async () =>
				{
					try
					{
						return await LoadCachedCalendar(iCalUrl);
					}
					catch (HttpRequestException ex)
					{
						var messageDisplayed = $"Failed to obtain calender {index + 1} data:\n{ex.Message}";
						errors?.AppendLine(messageDisplayed);
						ex.Data.Add("Message displayed", messageDisplayed);
						ex.Log(severity: Severity.Warning);
					}
					catch (SerializationException ex)
					{
						var messageDisplayed = $"Failed to parse calender {index + 1} data:\n{ex.Message}";
						errors?.AppendLine(messageDisplayed);
						ex.Data.Add("Message displayed", messageDisplayed);
						ex.Log(severity: Severity.Warning);
					}
					catch (Exception ex)
					{
						var messageDisplayed = $"Failed to obtain or parse calender {index + 1} data:\n{ex.Message}";
						errors?.AppendLine(messageDisplayed);
						ex.Data.Add("Message displayed", messageDisplayed);
						ex.Log();
					}
					return null;
				})
			);

			var calendars = new CalendarCollection();
			foreach (var calendar in (await Task.WhenAll(tasks)).Where(x => x is not null))
				calendars.Add(calendar);

			span?.Finish(SpanStatus.Ok);

			PerformanceMonitor.Trace($"Obtained calendars in {sw.Elapsed}");
			PerformanceMonitor.Trace(errors?.ToString());

			return calendars;
		}

		/// <summary>
		/// Returns a cached calender, or loads it using <see cref="LoadCalendarContent"/> and caches it for one minute.
		/// </summary>
		/// <param name="iCalUrl"></param>
		/// <returns></returns>
		private static async Task<Ical.Net.Calendar> LoadCachedCalendar(Uri iCalUrl)
		{
			if (_cache == null)
			{
				// Fallback to in-memory cache if not initialized
				_cache = new MemoryStringCacheService();
			}

			string content;
			//Cache http response, not the calendar
			using (MiniProfiler.Current.Step($"Getting calendar content from cache"))
			{
				var (found, cachedContent) = await _cache.TryGetValueAsync(iCalUrl.ToString());
				
				if (!found)
				{
					using (MiniProfiler.Current.Step($"Calendar not in cache, getting from url"))
						// Key not in cache, so get data.
						content = await LoadCalendarContent(iCalUrl);

					// Save data in cache.
					await _cache.SetAsync(iCalUrl.ToString(), content, TimeSpan.FromMinutes(1));
				}
				else
				{
					content = cachedContent;
				}
			}

			try
			{
				return LoadCalendar(content);
			}
			catch (Exception ex)
			{
				ex.Data.Add("RawCalendarContent", content);
				ex.Log(severity: Severity.Warning);
				throw;
			}
		}

		internal static Ical.Net.Calendar LoadCalendar(string content) => Ical.Net.Calendar.Load(content);

		private static async Task<string> LoadCalendarContent(Uri iCalUrl)
		{
			var request = await client.GetAsync(iCalUrl.ToString());

			request.EnsureSuccessStatusCode();

			return await request.Content.ReadAsStringAsync();
		}

		/// <summary>
		/// Converts a <see cref="CalDateTime"/> to the local system time as a <see cref="DateTime"/>.
		/// Returns <see langword="null"/> when <paramref name="dt"/> is <see langword="null"/>.
		/// </summary>
		private static DateTime? ToSystemLocal(this CalDateTime dt)
		{
			if (dt is null) return null;

			if (dt.IsUtc)
				return TimeZoneInfo.ConvertTimeFromUtc(dt.AsUtc, TimeZoneInfo.Local);
			if (dt.IsFloating)
				return dt.Value;

			return dt.ToTimeZone(TimeZoneInfo.Local.Id).Value;
		}
	}
}
