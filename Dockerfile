# Multi-stage Dockerfile for BANKWISE (ASP.NET Core 8 API + Static Frontend + SQL Init)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY backend/Bankwise.Api/Bankwise.Api.csproj backend/Bankwise.Api/
RUN dotnet restore backend/Bankwise.Api/Bankwise.Api.csproj

COPY backend/Bankwise.Api/ backend/Bankwise.Api/
RUN dotnet publish backend/Bankwise.Api/Bankwise.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./
COPY frontend/ ./frontend/
COPY database/ ./database/

ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "Bankwise.Api.dll"]
