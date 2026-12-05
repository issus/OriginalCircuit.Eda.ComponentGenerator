# The web service (REST API and MCP server) as a Linux container.
#
#   git submodule update --init --recursive
#   docker build -t ocgen-web .
#   docker run --rm -p 8080:8080 ocgen-web
#
# The service listens on port 8080 as a non-root user. Settings come from environment variables,
# e.g. -e Limits__GenerationTimeout=00:00:30 -e RateLimit__PermitsPerMinute=120. Behind a reverse
# proxy, set ASPNETCORE_FORWARDEDHEADERS_ENABLED=true so rate limiting sees client addresses.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/OriginalCircuit.Eda.ComponentGenerator.Web/OriginalCircuit.Eda.ComponentGenerator.Web.csproj \
        --configuration Release --output /app -p:CI=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcServer=0
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "OriginalCircuit.Eda.ComponentGenerator.Web.dll"]
