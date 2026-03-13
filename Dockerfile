FROM mcr.microsoft.com/dotnet/sdk:10.0-preview AS build
WORKDIR /src

COPY nuget.config ./
COPY Vectra.sln ./
COPY src/Vectra.Domain/Vectra.Domain.csproj src/Vectra.Domain/
COPY src/Vectra.Application/Vectra.Application.csproj src/Vectra.Application/
COPY src/Vectra.Infrastructure/Vectra.Infrastructure.csproj src/Vectra.Infrastructure/
COPY src/Vectra.Persistence/Vectra.Persistence.csproj src/Vectra.Persistence/
COPY src/Vectra.Vector/Vectra.Vector.csproj src/Vectra.Vector/
COPY src/Vectra.Api/Vectra.Api.csproj src/Vectra.Api/

RUN dotnet restore src/Vectra.Api/Vectra.Api.csproj

COPY src/ src/
RUN dotnet publish src/Vectra.Api/Vectra.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0-preview AS runtime
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Vectra.Api.dll"]
