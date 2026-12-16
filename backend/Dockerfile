FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src
COPY . .
RUN dotnet restore src/Travel.Api --locked-mode && dotnet publish src/Travel.Api --no-restore -c Release -o /out
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
COPY --from=build /out .
RUN mkdir /images /keys && chown app:app /images /keys
USER app
ENTRYPOINT ["dotnet","Travel.Api.dll"]
