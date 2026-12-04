#See https://aka.ms/containerfastmode to understand how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM mcr.microsoft.com/dotnet/aspnet:11.0-alpine AS base
WORKDIR /app
EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:11.0-alpine AS build
WORKDIR /src
COPY ["InkyCal.Models/.", "InkyCal.Models/."]
COPY ["InkyCal.Server/.", "InkyCal.Server/."]
COPY ["InkyCal.Server.Config/.", "InkyCal.Server.Config/."]
COPY ["InkyCal.Utils/.", "InkyCal.Utils/."]
COPY ["InkyCal.Data/.", "InkyCal.Data/."]
#COPY ["*.sln", "."]
RUN dotnet restore "InkyCal.Server/InkyCal.Server.csproj"
COPY . .
WORKDIR "/src/InkyCal.Server"
RUN dotnet build "InkyCal.Server.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "InkyCal.Server.csproj" -c Release -o /app/publish -r linux-musl-x64

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

# - ghostscript: required for the PDF renderer
# - icu-libs: addresses a globalization issue in the database, https://github.com/dotnet/SqlClient/issues/220#issue-498595465
# - tzdata: required for time zone information, https://github.com/dotnet/dotnet-docker/issues/1366#issuecomment-601888662
RUN apk --no-cache add ghostscript icu-libs tzdata
#ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false 

# Run as the non-root user the .NET images provide
USER $APP_UID

ENTRYPOINT ["dotnet", "InkyCal.Server.dll"]