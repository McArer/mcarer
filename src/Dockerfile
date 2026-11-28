# One Dockerfile for all four services. Build from the repo root:
#   docker build -f src/Dockerfile --build-arg SERVICE=Identity .
ARG SERVICE

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG SERVICE
WORKDIR /repo
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/ src/
RUN dotnet publish src/${SERVICE}/McArer.${SERVICE}/McArer.${SERVICE}.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG SERVICE
# The runtime image has no curl; the health check needs it.
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /app/logs && chown $APP_UID /app/logs
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080 \
    SERVICE_DLL=McArer.${SERVICE}.dll
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --retries=6 CMD curl -fsS http://localhost:8080/health/ready || exit 1
ENTRYPOINT ["sh", "-c", "exec dotnet $SERVICE_DLL"]
