FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY FallIAEntegrationBackend/FallIAEntegrationBackend.csproj FallIAEntegrationBackend/
RUN dotnet restore FallIAEntegrationBackend/FallIAEntegrationBackend.csproj

COPY FallIAEntegrationBackend/. ./FallIAEntegrationBackend/
WORKDIR /src/FallIAEntegrationBackend
RUN dotnet publish -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish .
# 🔥 Bu iki satırı ekle:
ENV ASPNETCORE_URLS=http://+:80
EXPOSE 80

ENTRYPOINT ["dotnet", "FallIAEntegrationBackend.dll"]
