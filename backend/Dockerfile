# Multi-stage build for the ValueCheck ASP.NET Core API (.NET 10).
# Build context is the ./backend folder.
FROM mcr.microsoft.com/dotnet/sdk:10.0.200 AS build
WORKDIR /src
COPY ValueCheck.Api/*.csproj ValueCheck.Api/
RUN dotnet restore ValueCheck.Api/ValueCheck.Api.csproj
COPY ValueCheck.Api/ ValueCheck.Api/
RUN dotnet publish ValueCheck.Api/ValueCheck.Api.csproj -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "ValueCheck.Api.dll"]
