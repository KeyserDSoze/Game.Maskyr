FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props global.json ./
COPY src/tools/MatchHarness/ src/tools/MatchHarness/
COPY src/unity/Assets/Maskyr/Runtime/Rules/ src/unity/Assets/Maskyr/Runtime/Rules/
COPY src/backend/Applications/Transport/MachineRequestGuard.cs src/backend/Applications/Transport/
RUN dotnet publish src/tools/MatchHarness/MatchHarness.csproj -c Release -o /app/publish /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0
USER root
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8099
ENTRYPOINT ["dotnet","Game.Maskyr.MatchHarness.dll","--native-training-container","8099"]
