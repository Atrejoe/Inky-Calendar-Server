// This file is used by Code Analysis to maintain SuppressMessage
// attributes that are applied to this project.
// Project-level suppressions either have no target or are given
// a specific target and scoped to a namespace, type, member, etc.

using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage("Reliability", "CA2007:Consider calling ConfigureAwait on the awaited task", Justification = "I don't know what to do yet", Scope = "module")]
[assembly: SuppressMessage("Globalization", "CA1303:Do not pass literals as localized parameters", Justification = "Some debugging tracing is not translated", Scope = "member", Target = "~M:InkyCal.Server.Startup.ConfigureServices(Microsoft.Extensions.DependencyInjection.IServiceCollection)")]
[assembly: SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Used with dependency injection", Scope = "member", Target = "~M:InkyCal.Server.Startup.ConfigureServices(Microsoft.Extensions.DependencyInjection.IServiceCollection)")]
[assembly: SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Used with dependency injection", Scope = "member", Target = "~M:InkyCal.Server.Startup.Configure(Microsoft.AspNetCore.Builder.IApplicationBuilder,Microsoft.AspNetCore.Hosting.IWebHostEnvironment)")]
[assembly: SuppressMessage("Major Code Smell", "S125:Sections of code should not be commented out", Justification = "I'm allowing comments", Scope = "module")]
[assembly: SuppressMessage("Minor Code Smell", "S1075:URIs should not be hardcoded", Justification = "Project Github url is hardcoded for now", Scope = "member", Target = "~M:InkyCal.Server.Startup.ConfigureServices(Microsoft.Extensions.DependencyInjection.IServiceCollection)")]
[assembly: SuppressMessage("Info Code Smell", "S1135:Track uses of \"TODO\" tags", Justification = "<Pending>", Scope = "member", Target = "~M:InkyCal.Server.Controllers.PanelController.ListNewspapers~System.Threading.Tasks.Task{Microsoft.AspNetCore.Mvc.ActionResult}")]
[assembly: SuppressMessage("Style", "VSSpell001:Spell Check", Justification = "env is a standard parameter name for environment", Scope = "member", Target = "~M:InkyCal.Server.Startup.Configure(Microsoft.AspNetCore.Builder.IApplicationBuilder,Microsoft.AspNetCore.Hosting.IWebHostEnvironment)")]
[assembly: SuppressMessage("Major Bug", "S6966:Awaitable method should be used", Justification = "Razor page shipped as source by Microsoft.AspNetCore.Identity.UI (contentFiles), cannot be changed", Scope = "type", Target = "~T:AspNetCoreGeneratedDocument.Areas_Identity_Pages_V4_Account_Manage__Layout")]
[assembly: SuppressMessage("Major Bug", "S6966:Awaitable method should be used", Justification = "Razor page shipped as source by Microsoft.AspNetCore.Identity.UI (contentFiles), cannot be changed", Scope = "type", Target = "~T:AspNetCoreGeneratedDocument.Areas_Identity_Pages_V5_Account_Manage__Layout")]
