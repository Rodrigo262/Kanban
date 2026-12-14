FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/BuildingBlocks/ src/BuildingBlocks/
COPY src/Identity.Api/ src/Identity.Api/
RUN dotnet publish src/Identity.Api/Identity.Api.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Identity.Api.dll"]
