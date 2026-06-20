FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/IndiaResearchAI.API/IndiaResearchAI.API.csproj", "src/IndiaResearchAI.API/"]
COPY ["src/IndiaResearchAI.Core/IndiaResearchAI.Core.csproj", "src/IndiaResearchAI.Core/"]
COPY ["src/IndiaResearchAI.Infrastructure/IndiaResearchAI.Infrastructure.csproj", "src/IndiaResearchAI.Infrastructure/"]
COPY ["src/IndiaResearchAI.Agents/IndiaResearchAI.Agents.csproj", "src/IndiaResearchAI.Agents/"]
RUN dotnet restore "src/IndiaResearchAI.API/IndiaResearchAI.API.csproj"
COPY . .
WORKDIR "/src/src/IndiaResearchAI.API"
RUN dotnet build "IndiaResearchAI.API.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "IndiaResearchAI.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "IndiaResearchAI.API.dll"]
