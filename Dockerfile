FROM mcr.microsoft.com/dotnet/aspnet:11.0.1@sha256:7307feb1b08419ff3d001b9f0280fbc090f5ec31f8de3caddac5b460e9e284a9 AS base
WORKDIR /app
EXPOSE 7297
USER app

FROM mcr.microsoft.com/dotnet/sdk:11.0.101@sha256:d50f6bd1a60bcc7a16eb0ea542e5663a7ddba5308a35f106c53e5c4465873831 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["nstuning-api.csproj", "."]
RUN dotnet restore "./nstuning-api.csproj"
COPY . .
RUN dotnet build "./nstuning-api.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./nstuning-api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS="http://*:7297"
USER app
ENTRYPOINT ["dotnet", "nstuning-api.dll"]
