# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY apps/student-api/PracticeManager.Api/PracticeManager.Api.csproj apps/student-api/PracticeManager.Api/
RUN dotnet restore apps/student-api/PracticeManager.Api/PracticeManager.Api.csproj

COPY apps/student-api/PracticeManager.Api/ apps/student-api/PracticeManager.Api/
WORKDIR /src/apps/student-api/PracticeManager.Api
RUN dotnet publish -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .
COPY templates /app/templates
RUN mkdir -p /app/Storage/documents

ENV ASPNETCORE_URLS=http://+:35068 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_NOLOGO=1 \
    Storage__Root=/app/Storage/documents \
    Templates__Root=/app/templates

EXPOSE 35068
ENTRYPOINT ["dotnet", "PracticeManager.Api.dll"]
