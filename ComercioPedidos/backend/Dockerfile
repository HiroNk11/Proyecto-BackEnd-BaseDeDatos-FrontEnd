FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ComercioPedidos.Application/ComercioPedidos.Application.csproj ComercioPedidos.Application/
COPY ComercioPedidos.Infrastructure/ComercioPedidos.Infrastructure.csproj ComercioPedidos.Infrastructure/
COPY ComercioPedidos.API/ComercioPedidos.API.csproj ComercioPedidos.API/
RUN dotnet restore ComercioPedidos.API/ComercioPedidos.API.csproj
COPY . .
RUN dotnet publish ComercioPedidos.API/ComercioPedidos.API.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
USER root
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "ComercioPedidos.API.dll"]
