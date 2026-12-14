FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/EliteFinanceiro.Shared/EliteFinanceiro.Shared.csproj src/EliteFinanceiro.Shared/
COPY src/EliteFinanceiro.Api/EliteFinanceiro.Api.csproj src/EliteFinanceiro.Api/
RUN dotnet restore src/EliteFinanceiro.Api/EliteFinanceiro.Api.csproj
COPY src/EliteFinanceiro.Shared/ src/EliteFinanceiro.Shared/
COPY src/EliteFinanceiro.Api/ src/EliteFinanceiro.Api/
RUN dotnet publish src/EliteFinanceiro.Api/EliteFinanceiro.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
ENV TZ=America/Sao_Paulo \
    ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080
WORKDIR /app
COPY --from=build /app .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "EliteFinanceiro.Api.dll"]
