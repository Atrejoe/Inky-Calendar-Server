using System;
using Microsoft.Data.SqlClient;

namespace InkyCal.Data.Tests
{
	internal static class ExceptionAnalysis
	{

		/// <summary>
		/// Whether the exception, or any exception it wraps, indicates that SQL Server cannot be reached.
		/// Entity Framework wraps connection errors it considers transient in an <see cref="InvalidOperationException"/>,
		/// xUnit wraps unexpected exceptions in a <see cref="Xunit.Sdk.ThrowsException"/>.
		/// </summary>
		internal static bool IsMissingSQLServerException(this Exception ex)
		{
			for (var current = ex; current is not null; current = current.InnerException)
			{
				if (current is SqlException sqlEx
					&& (
						sqlEx.Number == 53
						||
						// 11001: host not found, 11002: host not found, try again (depends on the answer of the DNS server)
						((sqlEx.Number is 11001 or 11002) && sqlEx.ErrorCode == -2146232060 && sqlEx.InnerException is System.Net.Sockets.SocketException)
						||
						(sqlEx.Number == 0 && sqlEx.ErrorCode == -2146232060 && sqlEx.InnerException is System.Net.Sockets.SocketException)
					))
					return true;
			}

			return false;
		}
	}
}
