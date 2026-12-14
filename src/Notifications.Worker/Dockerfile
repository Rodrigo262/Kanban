FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/BuildingBlocks/ src/BuildingBlocks/
COPY src/Notifications.Worker/ src/Notifications.Worker/
RUN dotnet publish src/Notifications.Worker/Notifications.Worker.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Notifications.Worker.dll"]
