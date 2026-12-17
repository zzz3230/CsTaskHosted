# Собирается из корня репозитория: docker build -f CsTask.Teacher/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Сначала только csproj — restore кешируется, пока не поменялись зависимости.
COPY CsTask.Contracts/CsTask.Contracts.csproj CsTask.Contracts/
COPY CsTask.Teacher/CsTask.Teacher.csproj CsTask.Teacher/
RUN dotnet restore CsTask.Teacher/CsTask.Teacher.csproj

COPY CsTask.Contracts/ CsTask.Contracts/
COPY CsTask.Teacher/ CsTask.Teacher/
RUN dotnet publish CsTask.Teacher/CsTask.Teacher.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "CsTask.Teacher.dll"]
