FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/Nina.Domain/Nina.Domain.csproj src/Nina.Domain/
COPY src/Nina.Application/Nina.Application.csproj src/Nina.Application/
COPY src/Nina.Infrastructure/Nina.Infrastructure.csproj src/Nina.Infrastructure/
COPY src/Nina.Api/Nina.Api.csproj src/Nina.Api/
RUN dotnet restore src/Nina.Api/Nina.Api.csproj

COPY src/ src/
RUN dotnet publish src/Nina.Api/Nina.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Nina.Api.dll"]
