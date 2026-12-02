# Build context must be the PaperFlow solution root (folder containing PaperFlow.Web/).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore "PaperFlow.Web/PaperFlow.Web.csproj"
RUN dotnet publish "PaperFlow.Web/PaperFlow.Web.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
# Preserve cookie / antiforgery keys across restarts. Named volume inherits ownership on first creation.
RUN mkdir -p /app/keys && chown -R $APP_UID:$APP_UID /app/keys
USER $APP_UID
ENTRYPOINT ["dotnet", "PaperFlow.Web.dll"]
