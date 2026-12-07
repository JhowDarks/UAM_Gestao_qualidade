FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Uam.Api/Uam.Api.csproj Uam.Api/
RUN dotnet restore Uam.Api/Uam.Api.csproj
COPY Uam.Api/ Uam.Api/
RUN dotnet publish Uam.Api/Uam.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Uam.Api.dll"]
