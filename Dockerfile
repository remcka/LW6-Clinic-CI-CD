# ---------- Етап 1: збірка (SDK) ----------
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY LW4/LW4.csproj LW4/
RUN dotnet restore LW4/LW4.csproj
COPY LW4/ LW4/
RUN dotnet publish LW4/LW4.csproj -c Release -o /app/publish --no-restore

# ---------- Етап 2: запуск (лише runtime) ----------
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "LW4.dll"]
