# Собирается из корня репозитория: docker build -f CsTask.History/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Сначала только csproj — restore кешируется, пока не поменялись зависимости.
COPY CsTask.Contracts/CsTask.Contracts.csproj CsTask.Contracts/
COPY CsTask.History/CsTask.History.csproj CsTask.History/
RUN dotnet restore CsTask.History/CsTask.History.csproj

COPY CsTask.Contracts/ CsTask.Contracts/
COPY CsTask.History/ CsTask.History/
RUN dotnet publish CsTask.History/CsTask.History.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "CsTask.History.dll"]
