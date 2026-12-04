FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restaurar antes de copiar o código aproveita o cache de camadas.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Vezz.Domain/Vezz.Domain.csproj src/Vezz.Domain/
COPY src/Vezz.Application/Vezz.Application.csproj src/Vezz.Application/
COPY src/Vezz.Infrastructure/Vezz.Infrastructure.csproj src/Vezz.Infrastructure/
COPY src/Vezz.Api/Vezz.Api.csproj src/Vezz.Api/
RUN dotnet restore src/Vezz.Api/Vezz.Api.csproj

COPY src/ src/
RUN dotnet publish src/Vezz.Api/Vezz.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Vezz.Api.dll"]
