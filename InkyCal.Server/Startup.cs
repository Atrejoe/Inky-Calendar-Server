using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json.Serialization;
using Bugsnag.AspNet.Core;
using InkyCal.Data;
using InkyCal.Server.Areas.Identity;
using InkyCal.Utils;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;
using StackExchange.Profiling.Storage;

namespace InkyCal.Server
{

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

	public class Startup
	{
		//public Startup(IConfiguration configuration)
		//{
		//	Configuration = configuration;
		//}

		//public IConfiguration Configuration { get; }

		public static readonly string Intro = @"A web API for <a href=""https://github.com/aceisace/Inky-Calendar"" target=""github"">InkyCal</a>, allows to offload panel-generating complexity to an easier to maintain web service.";

		private static (Utils.Caching.IImageCacheService, Utils.Caching.IStringCacheService) CreateCacheServices()
		{
			if (Config.Config.CacheType == Config.CacheType.Redis)
			{
				var redisConnectionString = Config.Config.RedisCacheConnectionString;
				if (!string.IsNullOrWhiteSpace(redisConnectionString))
				{
					var redis = ConnectRedis(redisConnectionString);
					return (new Utils.Caching.RedisCacheService(redis), new Utils.Caching.RedisStringCacheService(redis));
				}

				Console.WriteLine("Redis cache type selected but no connection string provided. Falling back to memory cache.");
			}
			else
				Console.WriteLine($"Using in-memory cache with size limit: {Config.Config.MemoryCacheSizeLimit:n0} bytes");

			return (new Utils.Caching.MemoryCacheService(Config.Config.MemoryCacheSizeLimit), new Utils.Caching.MemoryStringCacheService());
		}

		private static StackExchange.Redis.ConnectionMultiplexer ConnectRedis(string redisConnectionString)
		{
			Console.WriteLine($"Using Redis cache with connection string: {redisConnectionString.Split(',')[0]}...");

			// Configure Redis connection options for master-replica read/write splitting
			var configOptions = StackExchange.Redis.ConfigurationOptions.Parse(redisConnectionString);

			// For read/write splitting, we need to configure endpoints properly
			// The connection string should contain: redis-master:6379,redis-headless:6379
			// This allows writes to go to master and reads to be distributed

			// Configure connection behavior
			configOptions.AllowAdmin = false; // Don't allow admin commands
			configOptions.AbortOnConnectFail = false; // Don't fail immediately if connection fails

			// Enable read-from-replica preference for GET operations
			// Note: Writes (SET, lock operations) will always go to master
			configOptions.CommandMap = StackExchange.Redis.CommandMap.Default;

			Console.WriteLine($"Redis endpoints configured:");
			foreach (var endpoint in configOptions.EndPoints)
			{
				Console.WriteLine($"  - {endpoint}");
			}

			var redis = StackExchange.Redis.ConnectionMultiplexer.Connect(configOptions);

			// Log connection info
			Console.WriteLine($"Redis connection established:");
			Console.WriteLine($"  - Master: {redis.GetEndPoints()[0]}");
			Console.WriteLine($"  - Total endpoints: {redis.GetEndPoints().Length}");

			return redis;
		}

		// This method gets called by the runtime. Use this method to add services to the container.
		public static void ConfigureServices(IServiceCollection services)
		{
			IOpenAIService openAIService = !string.IsNullOrEmpty(Config.Config.OpenAIAPIKey)
				? new OpenAIService(Config.Config.OpenAIAPIKey, Config.Config.OpenAIImageModel)
				: new MockOpenAIService();

			services.AddSingleton<IOpenAIService>(openAIService);

			services.AddControllers();
			services.AddHealthChecks()
				.AddSqlServer(Config.Config.ConnectionString, failureStatus: HealthStatus.Degraded) // Some functions may work, non-user configured (or otherwise cached) methods
				.AddCheck<HealthChecks.CacheHealthCheck>("Cache", failureStatus: HealthStatus.Degraded, tags: new[] { "cache" });
			
			// Register cache service based on configuration
			var (imageCacheService, stringCacheService) = CreateCacheServices();

			// Register as singletons
			services.AddSingleton(imageCacheService);
			services.AddSingleton(stringCacheService);

			// With Redis, share the image generation rate limit across all pods (otherwise it applies per pod)
			if (imageCacheService is Utils.Caching.RedisCacheService redisCacheService)
				OpenAIService.SetRateLimiter(new Utils.RateLimiting.RedisImageGenerationRateLimiter(
					redisCacheService.Multiplexer,
					Config.Config.OpenAIImagePermitLimit,
					TimeSpan.FromSeconds(Config.Config.OpenAIImageRateLimitWindowSeconds)));

			// Initialize static cache services for backward compatibility
			Utils.IPanelRendererExtensions.SetCacheService(imageCacheService);
			Utils.DownloadCache.SetCacheService(imageCacheService);
			Utils.Calendar.ICalExtensions.SetCacheService(stringCacheService);
			Utils.PdfRendererHelper.SetCacheService(imageCacheService);

			//services.AddMvc().AddJsonOptions(options =>
			//{
			//    options.SerializerSettings.Converters.Add(new Newtonsoft.Json.Converters.StringEnumConverter());
			//    options.SerializerSettings.NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore;
			//});

			if (!string.IsNullOrEmpty(Config.Config.BugSnagAPIKey))
			{
				services.AddBugsnag(configuration =>
				{
					configuration.ApiKey = Config.Config.BugSnagAPIKey;
				});

				Bugsnag.InternalMiddleware.AttachGlobalMetadata = (report) => PerformanceMonitor.FillReport(report);
			}

			services.AddMvc()
				.AddJsonOptions(options =>
					options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter())
				);


			//Migrate on startup
			using (var db = new ApplicationDbContext())
			{

				Console.WriteLine($@"Applied migrations:");
				foreach (var migration in db.Database.GetAppliedMigrations())
					Console.WriteLine(migration);
				Console.WriteLine();

				Console.WriteLine(@"Available migrations:");
				foreach (var migration in db.Database.GetMigrations())
					Console.WriteLine(migration);
				Console.WriteLine();

				Console.WriteLine(@"Pending migrations:");
				foreach (var migration in db.Database.GetPendingMigrations())
					Console.WriteLine(migration);
				Console.WriteLine();

				bool isMigrationNeeded = db.Database.GetPendingMigrations().Any();
				if (isMigrationNeeded)
					db.Database.Migrate();
				else
					Console.WriteLine(@"No migrations required");
			}

			services.AddDatabaseDeveloperPageExceptionFilter();
			services.AddDbContext<ApplicationDbContext>(options =>
				options.UseSqlServer(
					Config.Config.ConnectionString,
					options =>
					{
						options.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.GetName().Name);
					}));

			services.AddDefaultIdentity<IdentityUser>(
				options =>
				{
					options.SignIn.RequireConfirmedAccount = false;
					options.Password.RequiredLength = 10;
				}
				)
				.AddEntityFrameworkStores<ApplicationDbContext>();

			services.AddRazorPages();
			services.AddServerSideBlazor();
			services.AddScoped<AuthenticationStateProvider, RevalidatingIdentityAuthenticationStateProvider<IdentityUser>>();
			//services.AddSingleton<WeatherForecastService>();

			// Register the Swagger generator, defining 1 or more Swagger documents
			services.AddSwaggerGen(c =>
			{
				c.SwaggerDoc("v1", new OpenApiInfo
				{
					Title = $"InkyCal Server",
					Version = "v1",
					Description = Intro,
					Contact = new OpenApiContact
					{
						Name = "Atrejoe",
						//Email = "devlog@cs.nl",
						Url = new Uri("https://github.com/Atrejoe")
					}
				});

				//c.DescribeAllEnumsAsStrings();

				Directory.GetFiles(AppContext.BaseDirectory, "*.xml", SearchOption.TopDirectoryOnly).ToList().ForEach(
					xmlFile =>
					c.IncludeXmlComments(xmlFile, includeControllerXmlComments: true)
				);

			});

			try
			{
				throw new NotificationException("Application has started");
			}
			catch (NotificationException ex)
			{
				ex.Log(severity: Severity.Info);
			}

			// Note .AddMiniProfiler() returns a IMiniProfilerBuilder for easy intellisense
			services.AddMiniProfiler(options =>
			{
				// All of this is optional. You can simply call .AddMiniProfiler() for all defaults

				// (Optional) Path to use for profiler URLs, default is /mini-profiler-resources
				options.RouteBasePath = "/profiler";

				// (Optional) Control storage
				// (default is 30 minutes in MemoryCacheStorage)
				// Note: MiniProfiler will not work if a SizeLimit is set on MemoryCache!
				//   See: https://github.com/MiniProfiler/dotnet/issues/501 for details
				(options.Storage as MemoryCacheStorage).CacheDuration = TimeSpan.FromMinutes(60);

				// (Optional) Control which SQL formatter to use, InlineFormatter is the default
				options.SqlFormatter = new StackExchange.Profiling.SqlFormatters.VerboseSqlServerFormatter(includeMetaData: true);

				// (Optional) To control authorization, you can use the Func<HttpRequest, bool> options:
				// (default is everyone can access profilers)
				//options.ResultsAuthorize = request => MyGetUserFunction(request).CanSeeMiniProfiler;
				options.ResultsAuthorizeAsync = async request =>
				{
					var context = request.HttpContext;

					var authResult = await context.AuthenticateAsync();
					if (!authResult.Succeeded)
						return false;

					var claimsPrincipal = authResult.Principal;
					return claimsPrincipal.Identity.IsAuthenticated;
				};
				//options.ResultsListAuthorize = request => MyGetUserFunction(request).CanSeeMiniProfiler;
				// Or, there are async versions available:
				//options.ResultsListAuthorize = async request => (await MyGetUserFunctionAsync(request)).CanSeeMiniProfiler;
				//options.ResultsListAuthorizeAsync = async request => (await MyGetUserFunctionAsync(request)).CanSeeMiniProfilerLists;

				options.ResultsListAuthorizeAsync = async request =>
				{
					var context = request.HttpContext;

					var authResult = await context.AuthenticateAsync();
					if (!authResult.Succeeded)
						return false;

					var claimsPrincipal = authResult.Principal;
					return claimsPrincipal.Identity.IsAuthenticated;
				};

				// (Optional)  To control which requests are profiled, use the Func<HttpRequest, bool> option:
				// (default is everything should be profiled)
				//options.ShouldProfile = request => MyShouldThisBeProfiledFunction(request);

				// (Optional) Profiles are stored under a user ID, function to get it:
				// (default is null, since above methods don't use it by default)
				//options.UserIdProvider = request => MyGetUserIdFunction(request);

				// (Optional) Swap out the entire profiler provider, if you want
				// (default handles async and works fine for almost all applications)
				//options.ProfilerProvider = new MyProfilerProvider();

				// (Optional) You can disable "Connection Open()", "Connection Close()" (and async variant) tracking.
				// (defaults to true, and connection opening/closing is tracked)
				options.TrackConnectionOpenClose = true;

				// (Optional) Use something other than the "light" color scheme.
				// (defaults to "light")
				options.ColorScheme = StackExchange.Profiling.ColorScheme.Auto;

				// The below are newer options, available in .NET Core 3.0 and above:

				// (Optional) You can disable MVC filter profiling
				// (defaults to true, and filters are profiled)
				options.EnableMvcFilterProfiling = true;
				// ...or only save filters that take over a certain millisecond duration (including their children)
				// (defaults to null, and all filters are profiled)
				// options.MvcFilterMinimumSaveMs = 1.0m;

				// (Optional) You can disable MVC view profiling
				// (defaults to true, and views are profiled)
				options.EnableMvcViewProfiling = true;
				// ...or only save views that take over a certain millisecond duration (including their children)
				// (defaults to null, and all views are profiled)
				// options.MvcViewMinimumSaveMs = 1.0m;

				options.EnableServerTimingHeader = true;

				options.IgnoredPaths.Add("/health");
				options.IgnoredPaths.Add("/_blazor");
				options.IgnoredPaths.Add("/_Host");
				options.IgnoredPaths.Add("/_host");
				options.IgnoredPaths.Add("/css");
				options.IgnoredPaths.Add(".js");
				options.IgnoredPaths.Add(".css");

				// (Optional) listen to any errors that occur within MiniProfiler itself
				// options.OnInternalError = e => MyExceptionLogger(e);

				// (Optional - not recommended) You can enable a heavy debug mode with stacks and tooltips when using memory storage
				// It has a lot of overhead vs. normal profiling and should only be used with that in mind
				// (defaults to false, debug/heavy mode is off)
				//options.EnableDebugMode = true;
			}).AddEntityFramework();
		}

		// This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
		public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
		{
			if (env.IsDevelopment())
			{
				app.UseDeveloperExceptionPage();
			}

			app.UseMiniProfiler();

			app.UseHttpsRedirection();
			app.UseStaticFiles();
			app.UseRouting();

			app.UseForwardedHeaders(new ForwardedHeadersOptions
			{
				ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
			});

			app.UseAuthorization();
			app.UseAuthentication();

			//app.UseEndpoints(endpoints =>
			//{
			//	endpoints.MapControllers();
			//	endpoints.MapBlazorHub();
			//});

			// Enable middleware to serve generated Swagger as a JSON endpoint.
			app.UseSwagger(options => {
				options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
			});

			// Enable middleware to serve swagger-ui (HTML, JS, CSS, etc.), 
			// specifying the Swagger JSON endpoint.
			app.UseSwaggerUI(c =>
			{
				c.SwaggerEndpoint("/swagger/v1/swagger.json", "Inky Calender service V1");
				c.EnableDeepLinking();
			});

			//var option = new RewriteOptions();
			//option.AddRedirect("^$", "swagger");

			//app.UseRewriter(option);

			app.UseEndpoints(endpoints =>
			{
				endpoints.MapControllers();
				endpoints.MapBlazorHub();
				endpoints.MapFallbackToPage("/_Host");
				endpoints.MapHealthChecks("/health"
				, new HealthCheckOptions
				{
					ResultStatusCodes =
						{
							[HealthStatus.Healthy] = StatusCodes.Status200OK,
							[HealthStatus.Degraded] = StatusCodes.Status417ExpectationFailed,
							[HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable
						},
					// In time an improved dashboard could be added instead:
					// https://github.com/Xabaril/AspNetCore.Diagnostics.HealthChecks#HealthCheckUI
					ResponseWriter = WriteHealthResponse
				});
			});
		}

		/// <summary>
		/// Writes the health check result as text, with the details of each check for authenticated users.
		/// </summary>
		private static async Task WriteHealthResponse(HttpContext context, HealthReport health)
		{
			await context.Response.WriteAsync($"[{health.Status}] - {HealthStatusMessage(health.Status)}", context.RequestAborted);

			// Authenticated users see more details
			if (!(context.User?.Identity?.IsAuthenticated).GetValueOrDefault())
				return;

			foreach (var check in health.Entries)
			{
				await context.Response.WriteAsync(FormatHealthCheck(check.Key, check.Value), context.RequestAborted);

				// Show additional data for cache health check
				if (check.Key.Equals("Cache", StringComparison.OrdinalIgnoreCase))
					foreach (var data in check.Value.Data)
						await context.Response.WriteAsync($"\n   • {data.Key}: {data.Value}", context.RequestAborted);
			}
		}

		private static string HealthStatusMessage(HealthStatus status) => status switch
		{
			HealthStatus.Unhealthy => "I don't feel too well, please restart me.",
			HealthStatus.Degraded => "I don't feel too well, but it's not my fault. Do not restart me.",
			HealthStatus.Healthy => "I'm super, thanks for asking!",
			_ => string.Empty
		};

		/// <summary>
		/// Duration, name, status, description, tags and error message (no stack trace) of a health check.
		/// </summary>
		private static string FormatHealthCheck(string name, HealthReportEntry entry)
		{
			var description = string.IsNullOrWhiteSpace(entry.Description) || string.Equals(entry.Description, entry.ToString())
				? ""
				: $"- {entry.Description} ";
			var tags = entry.Tags.Any()
				? $"[{string.Join(",", entry.Tags)}] "
				: "";

			return $"\n - [{entry.Duration:c}] \"{name}\" : {entry.Status} {description}{tags}{entry.Exception?.Message}";
		}
	}
}
