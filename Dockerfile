# syntax=docker/dockerfile:1
# 前端：Node 建置 Vue → Crm.Web/wwwroot/app
FROM node:20-alpine AS frontend
WORKDIR /src/Crm.Web/ClientApp
COPY src/Crm.Web/ClientApp/package.json src/Crm.Web/ClientApp/package-lock.json ./
RUN npm ci
COPY src/Crm.Web/ClientApp/ ./
RUN npm run build

# 後端：.NET 發佈
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/ ./
COPY --from=frontend /src/Crm.Web/wwwroot ./Crm.Web/wwwroot
RUN dotnet restore Crm.sln
RUN dotnet publish Crm.Web/Crm.Web.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "Crm.Web.dll"]
