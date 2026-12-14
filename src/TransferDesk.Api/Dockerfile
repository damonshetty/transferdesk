FROM node:22-bookworm-slim AS ui
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY TransferDesk.sln Directory.Build.props global.json ./
COPY src/ src/
COPY config/ config/
COPY prompts/ prompts/
COPY docs/ docs/
COPY eval/ eval/
RUN dotnet publish src/TransferDesk.Api/TransferDesk.Api.csproj -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /data \
    && chown app:app /data
USER app
WORKDIR /app
COPY --from=build /app .
COPY --from=ui /web/dist/web/browser ./wwwroot
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "TransferDesk.Api.dll"]
