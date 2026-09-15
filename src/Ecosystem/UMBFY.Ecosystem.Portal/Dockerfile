FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore src/Ecosystem/UMBFY.Ecosystem.Portal/UMBFY.Ecosystem.Portal.csproj
RUN dotnet publish src/Ecosystem/UMBFY.Ecosystem.Portal/UMBFY.Ecosystem.Portal.csproj -c Release -o /app/publish --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "UMBFY.Ecosystem.Portal.dll"]
