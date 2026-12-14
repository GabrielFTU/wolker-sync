FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/EliteFinanceiro.Shared/EliteFinanceiro.Shared.csproj src/EliteFinanceiro.Shared/
COPY src/EliteSync/EliteSync.csproj src/EliteSync/
RUN dotnet restore src/EliteSync/EliteSync.csproj
COPY src/EliteFinanceiro.Shared/ src/EliteFinanceiro.Shared/
COPY src/EliteSync/ src/EliteSync/
RUN dotnet publish src/EliteSync/EliteSync.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:8.0 AS runtime
ENV TZ=America/Sao_Paulo \
    DOTNET_ENVIRONMENT=Production
WORKDIR /app
COPY --from=build /app .
USER app
ENTRYPOINT ["dotnet", "EliteSync.dll"]
