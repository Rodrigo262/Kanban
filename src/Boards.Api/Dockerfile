FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/BuildingBlocks/ src/BuildingBlocks/
COPY src/Boards.Api/ src/Boards.Api/
RUN dotnet publish src/Boards.Api/Boards.Api.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Boards.Api.dll"]
