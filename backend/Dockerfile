# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/ClinicScheduling.Api/ClinicScheduling.Api.csproj src/ClinicScheduling.Api/
RUN dotnet restore src/ClinicScheduling.Api/ClinicScheduling.Api.csproj
COPY src/ src/
RUN dotnet publish src/ClinicScheduling.Api/ClinicScheduling.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "ClinicScheduling.Api.dll"]
