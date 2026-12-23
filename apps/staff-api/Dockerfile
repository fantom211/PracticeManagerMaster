FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY PracticeManager.Staff.Domain/PracticeManager.Staff.Domain.csproj PracticeManager.Staff.Domain/
COPY PracticeManager.Staff.Application/PracticeManager.Staff.Application.csproj PracticeManager.Staff.Application/
COPY PracticeManager.Staff.Infrastructure/PracticeManager.Staff.Infrastructure.csproj PracticeManager.Staff.Infrastructure/
COPY PracticeManager.Staff.Api/PracticeManager.Staff.Api.csproj PracticeManager.Staff.Api/
RUN dotnet restore PracticeManager.Staff.Api/PracticeManager.Staff.Api.csproj
COPY PracticeManager.Staff.Domain/ PracticeManager.Staff.Domain/
COPY PracticeManager.Staff.Application/ PracticeManager.Staff.Application/
COPY PracticeManager.Staff.Infrastructure/ PracticeManager.Staff.Infrastructure/
COPY PracticeManager.Staff.Api/ PracticeManager.Staff.Api/
RUN dotnet publish PracticeManager.Staff.Api/PracticeManager.Staff.Api.csproj -c Release --no-restore -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
USER root
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out/ ./
COPY templates/ /app/templates/
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:35069 \
    urls=http://+:35069 \
    Storage__Root=/app/storage \
    Templates__Root=/app/templates
RUN mkdir -p /app/storage /app/logs && chown -R app:app /app
USER app
EXPOSE 35069
HEALTHCHECK --interval=15s --timeout=5s --start-period=60s --retries=5 CMD curl -fsS http://127.0.0.1:35069/ready || exit 1
ENTRYPOINT ["dotnet", "PracticeManager.Staff.Api.dll"]
