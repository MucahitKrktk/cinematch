FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Directory.Build.props CineMatch.sln ./
COPY src/CineMatch.Domain/CineMatch.Domain.csproj src/CineMatch.Domain/
COPY src/CineMatch.Application/CineMatch.Application.csproj src/CineMatch.Application/
COPY src/CineMatch.Infrastructure/CineMatch.Infrastructure.csproj src/CineMatch.Infrastructure/
COPY src/CineMatch.Api/CineMatch.Api.csproj src/CineMatch.Api/
RUN dotnet restore src/CineMatch.Api/CineMatch.Api.csproj
COPY src/ src/
RUN dotnet publish src/CineMatch.Api/CineMatch.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "CineMatch.Api.dll"]
