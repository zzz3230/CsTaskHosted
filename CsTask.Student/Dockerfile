# Собирается из корня репозитория: docker build -f CsTask.Student/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Сначала только csproj — restore кешируется, пока не поменялись зависимости.
COPY CsTask.Contracts/CsTask.Contracts.csproj CsTask.Contracts/
COPY CsTask.Student/CsTask.Student.csproj CsTask.Student/
RUN dotnet restore CsTask.Student/CsTask.Student.csproj

COPY CsTask.Contracts/ CsTask.Contracts/
COPY CsTask.Student/ CsTask.Student/
RUN dotnet publish CsTask.Student/CsTask.Student.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "CsTask.Student.dll"]
