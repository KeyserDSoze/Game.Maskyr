FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props global.json ./
COPY src/backend/Domains/Domains.csproj src/backend/Domains/
COPY src/backend/Business/Business.csproj src/backend/Business/
COPY src/backend/Infrastructures/Infrastructures.csproj src/backend/Infrastructures/
COPY src/backend/Applications/Applications.csproj src/backend/Applications/
RUN dotnet restore src/backend/Applications/Applications.csproj
COPY src/backend/ src/backend/
RUN dotnet publish src/backend/Applications/Applications.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
USER root
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Game.Maskyr.Applications.dll"]
