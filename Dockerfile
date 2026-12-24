# Multi-stage Dockerfile for MiniHelpdesk (.NET 10)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY MiniHelpdesk.sln ./
COPY src/MiniHelpdesk.Domain/MiniHelpdesk.Domain.csproj src/MiniHelpdesk.Domain/
COPY src/MiniHelpdesk.Application/MiniHelpdesk.Application.csproj src/MiniHelpdesk.Application/
COPY src/MiniHelpdesk.Infrastructure/MiniHelpdesk.Infrastructure.csproj src/MiniHelpdesk.Infrastructure/
COPY src/MiniHelpdesk.API/MiniHelpdesk.API.csproj src/MiniHelpdesk.API/

RUN dotnet restore src/MiniHelpdesk.API/MiniHelpdesk.API.csproj

COPY src/ src/
RUN dotnet publish src/MiniHelpdesk.API/MiniHelpdesk.API.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish ./
USER app

ENTRYPOINT ["dotnet", "MiniHelpdesk.API.dll"]
