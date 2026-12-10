FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY Tracker.csproj ./
RUN dotnet restore

COPY . ./
RUN dotnet publish -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app

COPY --from=build /out/ ./
RUN install -d -o app -g app /home/app/.aspnet/DataProtection-Keys
USER $APP_UID

ENTRYPOINT ["dotnet", "Tracker.dll"]